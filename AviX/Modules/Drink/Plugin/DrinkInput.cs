// Lecture directe du declencheur AVIX Drink, comme l'appli Windows (pygame / keyboard) :
//  - boutons des volants, button box, pedaliers... via DirectInput (SharpDX.DirectInput.dll, livre avec SimHub, charge par reflexion :
//    aucune dependance de compilation) ; jusqu'a 128 boutons par peripherique ;
//  - touches du clavier via GetAsyncKeyState (fonctionne aussi quand le jeu a le focus).
//  On lit l'appui ET le relachement (le mode « tant que j'appuie » en a besoin : les actions SimHub d'AviX ne voient que l'appui).
//  Mode apprentissage : le prochain bouton ou la prochaine touche pressee devient le declencheur (Echap annule, 15 s max).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Avix.Drink.Core;
using Avix.Suite;

namespace Avix.Drink
{
    internal sealed class DrinkInput : IDisposable
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

        sealed class Pad { public Guid Guid; public string Name; public object Joystick; public bool[] Prev = new bool[0]; }

        // ---------------------------------------------------------------- DirectInput par reflexion
        Assembly _asm;
        object _di;
        Type _joyType, _devClass, _enumFlags;
        MethodInfo _getDevices, _acquire, _poll, _getState, _unacquire;
        PropertyInfo _buttons;
        readonly List<Pad> _pads = new List<Pad>();
        double _lastScan = -100;
        public string DirectInputError = "";

        readonly bool[] _keyPrev = new bool[256];
        public bool LastDown;              // etat courant du declencheur
        public bool DeviceMissing;         // le peripherique du declencheur n'est pas branche

        public bool Learning { get; private set; }
        double _learnUntil;
        public Action<DrinkBinding> Learned = b => { };
        public Action LearnCancelled = () => { };

        public IEnumerable<string> PadNames { get { lock (_pads) return _pads.Select(p => p.Name).ToList(); } }

        bool LoadDirectInput()
        {
            if (_di != null) return true;
            if (DirectInputError != "") return false;
            try
            {
                _asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SharpDX.DirectInput");
                if (_asm == null)
                {
                    string dir = AppDomain.CurrentDomain.BaseDirectory;
                    string path = Path.Combine(dir, "SharpDX.DirectInput.dll");
                    if (!File.Exists(path)) { DirectInputError = "SharpDX.DirectInput.dll absent du dossier de SimHub : seul le clavier est disponible."; return false; }
                    _asm = Assembly.LoadFrom(path);
                }
                var diType = _asm.GetType("SharpDX.DirectInput.DirectInput", true);
                _joyType = _asm.GetType("SharpDX.DirectInput.Joystick", true);
                _devClass = _asm.GetType("SharpDX.DirectInput.DeviceClass", true);
                _enumFlags = _asm.GetType("SharpDX.DirectInput.DeviceEnumerationFlags", true);
                _di = Activator.CreateInstance(diType);
                _getDevices = diType.GetMethod("GetDevices", new[] { _devClass, _enumFlags });
                _acquire = _joyType.GetMethod("Acquire", Type.EmptyTypes);
                _unacquire = _joyType.GetMethod("Unacquire", Type.EmptyTypes);
                _poll = _joyType.GetMethod("Poll", Type.EmptyTypes);
                _getState = _joyType.GetMethod("GetCurrentState", Type.EmptyTypes);
                _buttons = _getState.ReturnType.GetProperty("Buttons");
                if (_getDevices == null || _acquire == null || _getState == null || _buttons == null) throw new MissingMethodException("API SharpDX.DirectInput inattendue");
                return true;
            }
            catch (Exception ex)
            {
                DirectInputError = "Lecture des volants indisponible (" + ex.Message + ") : seul le clavier est disponible.";
                SuiteLog.Error("Drink DirectInput : " + ex);
                _di = null;
                return false;
            }
        }

        /// <summary>Liste les peripheriques branches (toutes les 3 s : branchement a chaud).</summary>
        void Rescan(double now, bool force)
        {
            if (!force && now - _lastScan < 3) return;
            _lastScan = now;
            if (!LoadDirectInput()) return;
            try
            {
                object gameControl = Enum.Parse(_devClass, "GameControl"), attached = Enum.Parse(_enumFlags, "AttachedOnly");
                var list = (IEnumerable)_getDevices.Invoke(_di, new[] { gameControl, attached });
                var found = new List<KeyValuePair<Guid, string>>();
                foreach (var inst in list)
                {
                    var t = inst.GetType();
                    var g = (Guid)t.GetProperty("InstanceGuid").GetValue(inst, null);
                    string name = ((t.GetProperty("InstanceName").GetValue(inst, null) as string) ?? "").Trim();
                    if (name == "") name = ((t.GetProperty("ProductName").GetValue(inst, null) as string) ?? "").Trim();
                    found.Add(new KeyValuePair<Guid, string>(g, name));
                }
                lock (_pads)
                {
                    foreach (var p in _pads.Where(p => !found.Any(f => f.Key == p.Guid)).ToList()) { Release(p); _pads.Remove(p); }
                    foreach (var f in found)
                    {
                        if (_pads.Any(p => p.Guid == f.Key)) continue;
                        try
                        {
                            var joy = Activator.CreateInstance(_joyType, _di, f.Key);
                            _acquire.Invoke(joy, null);
                            _pads.Add(new Pad { Guid = f.Key, Name = f.Value, Joystick = joy });
                        }
                        catch (Exception) { }
                    }
                }
            }
            catch (Exception ex) { SuiteLog.Error("Drink : liste des volants : " + ex.Message); }
        }

        void Release(Pad p)
        {
            try { if (_unacquire != null) _unacquire.Invoke(p.Joystick, null); } catch (Exception) { }
            try { var d = p.Joystick as IDisposable; if (d != null) d.Dispose(); } catch (Exception) { }
        }

        bool[] Read(Pad p)
        {
            try
            {
                try { _poll.Invoke(p.Joystick, null); } catch (Exception) { _acquire.Invoke(p.Joystick, null); _poll.Invoke(p.Joystick, null); }
                var st = _getState.Invoke(p.Joystick, null);
                return (_buttons.GetValue(st, null) as bool[]) ?? new bool[0];
            }
            catch (Exception) { return null; }                           // debranche : sera retire au prochain balayage
        }

        // ---------------------------------------------------------------- apprentissage
        public void StartLearn(double now)
        {
            Learning = true; _learnUntil = now + 15;
            Rescan(now, true);
            lock (_pads) foreach (var p in _pads) { var b = Read(p); p.Prev = b ?? new bool[0]; }
            for (int k = 0; k < 256; k++) _keyPrev[k] = KeyDown(k);
        }

        public void CancelLearn() { if (Learning) { Learning = false; LearnCancelled(); } }

        static bool KeyDown(int vk) { try { return (GetAsyncKeyState(vk) & 0x8000) != 0; } catch (Exception) { return false; } }

        static bool LearnableKey(int vk)
        {
            if (vk < 0x08 || vk > 0xFE) return false;
            if (vk >= 0xA0 && vk <= 0xA5) return false;                   // Maj / Ctrl / Alt gauche-droite : on garde les codes generiques
            if (vk == 0x5B || vk == 0x5C || vk == 0x1B) return false;     // touches Windows, Echap (annule)
            return true;
        }

        /// <summary>A appeler ~100 fois/s. Renvoie l'etat du declencheur (appuye ou non).</summary>
        public bool Poll(DrinkBinding b, double now)
        {
            Rescan(now, false);
            if (Learning)
            {
                if (now > _learnUntil || KeyDown(0x1B)) { Learning = false; LearnCancelled(); return false; }
                lock (_pads)
                    foreach (var p in _pads)
                    {
                        var cur = Read(p); if (cur == null) continue;
                        for (int i = 0; i < cur.Length; i++)
                            if (cur[i] && (i >= p.Prev.Length || !p.Prev[i]))
                            {
                                Learning = false;
                                Learned(new DrinkBinding { Type = "gamepad", DeviceGuid = p.Guid.ToString(), DeviceName = p.Name, Button = i });
                                p.Prev = cur;
                                LastDown = true;                          // le bouton est encore enfonce : pas de gorgee a l'apprentissage
                                return true;
                            }
                        p.Prev = cur;
                    }
                for (int k = 0; k < 256; k++)
                {
                    bool d = KeyDown(k);
                    if (d && !_keyPrev[k] && LearnableKey(k))
                    {
                        Learning = false;
                        Learned(new DrinkBinding { Type = "keyboard", Key = k, KeyName = KeyNames.Name(k) });
                        _keyPrev[k] = d;
                        LastDown = true;
                        return true;
                    }
                    _keyPrev[k] = d;
                }
                return LastDown;
            }

            DeviceMissing = false;
            if (b == null || !b.IsSet) { LastDown = false; return false; }
            if (b.Type == "keyboard") { LastDown = KeyDown(b.Key); return LastDown; }

            Pad pad = null;
            lock (_pads)
            {
                Guid g;
                if (Guid.TryParse(b.DeviceGuid ?? "", out g)) pad = _pads.FirstOrDefault(p => p.Guid == g);
                if (pad == null && b.DeviceName != "") pad = _pads.FirstOrDefault(p => string.Equals(p.Name, b.DeviceName, StringComparison.OrdinalIgnoreCase));
                if (pad == null && b.DeviceName == "" && _pads.Count > 0) pad = _pads[0];   // reglage importe de l'ancienne appli sans nom
                if (pad == null) { DeviceMissing = true; LastDown = false; return false; }
                var cur = Read(pad);
                if (cur == null) { DeviceMissing = true; LastDown = false; return false; }
                LastDown = b.Button < cur.Length && cur[b.Button];
            }
            return LastDown;
        }

        public void Dispose()
        {
            lock (_pads) { foreach (var p in _pads) Release(p); _pads.Clear(); }
            try { var d = _di as IDisposable; if (d != null) d.Dispose(); } catch (Exception) { }
            _di = null;
        }
    }
}
