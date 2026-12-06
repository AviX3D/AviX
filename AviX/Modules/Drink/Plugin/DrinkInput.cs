// Lecture directe du declencheur AVIX Drink :
//  - volants, button box, pedaliers, frein a main... via DirectInput (SharpDX.DirectInput.dll, livre avec SimHub, charge par
//    reflexion : aucune dependance de compilation) ; 128 boutons + 4 croix (POV) par peripherique ;
//  - touches du clavier via GetAsyncKeyState (fonctionne aussi quand le jeu a le focus).
//  V2 de la lecture (les volants et button box etaient mal pris en compte) :
//  - TOUS les peripheriques de jeu sont listes (classe « All ») : beaucoup de button box, de modules de volant et de pedaliers
//    se declarent « Supplemental » / « Device » et etaient invisibles avec la seule classe GameControl ;
//  - le balayage (branchement a chaud) tourne sur son propre fil : GetDevices peut prendre plusieurs centaines de ms avec
//    certains pilotes et bloquait la boucle 100 Hz (appuis rates, gorgees en retard) ;
//  - lecture bufferisee (DirectInput garde chaque appui entre deux lectures) EN PLUS de l'etat courant : les impulsions
//    courtes (encodeurs, palettes, boutons « momentanes » des button box) ne sont plus perdues ;
//  - croix / chapeau (POV) utilisables comme declencheur ; niveau de cooperation « arriere-plan, non exclusif » ;
//  - choix du peripherique : instance, puis modele + rang (deux button box identiques), puis nom ; plus de « premier venu ».
//  On lit l'appui ET le relachement (le mode « tant que j'appuie » en a besoin : les actions SimHub d'AviX ne voient que l'appui).
//  Mode apprentissage : le prochain bouton, direction de croix ou touche pressee devient le declencheur (Echap annule, 15 s max).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Avix.Drink.Core;
using Avix.Suite;

namespace Avix.Drink
{
    internal sealed class DrinkInput : IDisposable
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);

        sealed class Pad
        {
            public DrinkPadInfo Info;
            public object Joystick;
            public bool Buffered;                     // lecture bufferisee disponible
            public bool Fresh = true;                 // pas encore de reference (ne rien declencher a la 1re lecture)
            public int Errors;                        // lectures ratees d'affilee (debranche ?)
            public readonly DrinkPadButtons Btn = new DrinkPadButtons();
        }

        // ---------------------------------------------------------------- DirectInput par reflexion
        Assembly _asm;
        object _di;
        Type _joyType, _devClass, _enumFlags, _coopType;
        MethodInfo _getDevices, _acquire, _poll, _getState, _unacquire, _getBuffered, _setCoop;
        PropertyInfo _buttons, _povs, _properties, _caps;
        public string DirectInputError = "";

        readonly object _padLock = new object();
        List<Pad> _pads = new List<Pad>();
        Pad _active;                                   // peripherique du declencheur au cycle precedent

        Thread _scanThread;
        volatile bool _run = true;
        readonly AutoResetEvent _scanNow = new AutoResetEvent(true);
        public double ScanMs;                          // duree du dernier balayage (diagnostic)

        readonly bool[] _keyPrev = new bool[256];
        public bool LastDown;              // etat courant du declencheur
        public bool DeviceMissing;         // le peripherique du declencheur n'est pas branche

        public bool Learning { get; private set; }
        double _learnUntil;
        public Action<DrinkBinding> Learned = b => { };
        public Action LearnCancelled = () => { };

        public IEnumerable<string> PadNames { get { lock (_padLock) return _pads.Select(p => p.Info.Label).ToList(); } }

        /// <summary>Peripheriques vus (pour l'affichage) : nom, type, nombre de boutons / croix.</summary>
        public List<DrinkPadInfo> Pads { get { lock (_padLock) return _pads.Select(p => p.Info).ToList(); } }

        public DrinkInput()
        {
            _scanThread = new Thread(ScanLoop) { IsBackground = true, Name = "AvixDrink-devices", Priority = ThreadPriority.BelowNormal };
            _scanThread.Start();
        }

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
                _coopType = _asm.GetType("SharpDX.DirectInput.CooperativeLevel", false);
                _getDevices = diType.GetMethod("GetDevices", new[] { _devClass, _enumFlags });
                _acquire = _joyType.GetMethod("Acquire", Type.EmptyTypes);
                _unacquire = _joyType.GetMethod("Unacquire", Type.EmptyTypes);
                _poll = _joyType.GetMethod("Poll", Type.EmptyTypes);
                _getState = _joyType.GetMethod("GetCurrentState", Type.EmptyTypes);
                _getBuffered = _joyType.GetMethod("GetBufferedData", Type.EmptyTypes);
                if (_coopType != null) _setCoop = _joyType.GetMethod("SetCooperativeLevel", new[] { typeof(IntPtr), _coopType });
                _properties = _joyType.GetProperty("Properties");
                _caps = _joyType.GetProperty("Capabilities");
                if (_getState != null)
                {
                    _buttons = _getState.ReturnType.GetProperty("Buttons");
                    _povs = _getState.ReturnType.GetProperty("PointOfViewControllers");
                }
                if (_getDevices == null || _acquire == null || _getState == null || _buttons == null) throw new MissingMethodException("API SharpDX.DirectInput inattendue");
                _di = Activator.CreateInstance(diType);
                return true;
            }
            catch (Exception ex)
            {
                DirectInputError = "Lecture des volants indisponible (" + Msg(ex) + ") : seul le clavier est disponible.";
                SuiteLog.Error("Drink DirectInput : " + ex);
                _di = null;
                return false;
            }
        }

        static string Msg(Exception ex) { var t = ex as TargetInvocationException; return (t != null && t.InnerException != null ? t.InnerException : ex).Message; }

        // ---------------------------------------------------------------- balayage (fil a part, toutes les 3 s ou sur demande)
        void ScanLoop()
        {
            while (_run)
            {
                _scanNow.WaitOne(3000);
                if (!_run) break;
                try { Scan(); }
                catch (Exception ex) { SuiteLog.Error("Drink : liste des volants : " + Msg(ex)); }
            }
        }

        public void RequestScan() { _scanNow.Set(); }

        static readonly string[] SkipTypes = { "Mouse", "Keyboard", "ScreenPointer" };

        void Scan()
        {
            if (!LoadDirectInput()) return;
            var sw = Stopwatch.StartNew();
            object all = Enum.Parse(_devClass, "All"), attached = Enum.Parse(_enumFlags, "AttachedOnly");
            var list = (IEnumerable)_getDevices.Invoke(_di, new[] { all, attached });
            var found = new List<DrinkPadInfo>();
            foreach (var inst in list)
            {
                var t = inst.GetType();
                string type = Convert.ToString(Prop(t, inst, "Type") ?? "");
                if (SkipTypes.Contains(type)) continue;
                var info = new DrinkPadInfo
                {
                    Instance = (Guid)Prop(t, inst, "InstanceGuid"),
                    Product = Prop(t, inst, "ProductGuid") is Guid ? (Guid)Prop(t, inst, "ProductGuid") : Guid.Empty,
                    Name = ((Prop(t, inst, "InstanceName") as string) ?? "").Trim(),
                    Kind = KindText(type),
                };
                if (info.Name == "") info.Name = ((Prop(t, inst, "ProductName") as string) ?? "").Trim();
                if (found.Any(f => f.Instance == info.Instance)) continue;
                found.Add(info);
            }
            DrinkPads.AssignOrdinals(found);

            List<Pad> old;
            lock (_padLock) old = _pads;
            var next = new List<Pad>();
            var created = new List<Pad>();
            foreach (var f in found)
            {
                var keep = old.FirstOrDefault(p => p.Info.Instance == f.Instance && p.Errors < 50);
                if (keep != null) { f.Buttons = keep.Info.Buttons; f.Povs = keep.Info.Povs; keep.Info = f; next.Add(keep); continue; }
                var pad = Open(f);
                if (pad == null) continue;
                if (pad.Info.Buttons + pad.Info.Povs == 0) { Release(pad); continue; }      // pas de bouton (souris HID, capteur...) : inutile
                next.Add(pad); created.Add(pad);
            }
            List<Pad> gone;
            lock (_padLock)
            {
                gone = _pads.Where(p => !next.Contains(p)).ToList();
                _pads = next;
                if (_active != null && !next.Contains(_active)) _active = null;
                foreach (var p in gone) Release(p);
            }
            sw.Stop();
            ScanMs = sw.Elapsed.TotalMilliseconds;
            foreach (var p in created) SuiteLog.Info("Drink : peripherique « " + p.Info.Label + " » (" + p.Info.Kind + ", " + p.Info.Buttons + " boutons, " + p.Info.Povs + " croix" + (p.Buffered ? "" : ", sans buffer") + ")");
            foreach (var p in gone) SuiteLog.Info("Drink : peripherique retire « " + p.Info.Label + " »");
        }

        static object Prop(Type t, object o, string name)
        {
            try { var p = t.GetProperty(name); return p == null ? null : p.GetValue(o, null); } catch (Exception) { return null; }
        }

        static string KindText(string type)
        {
            switch (type)
            {
                case "Driving": return "volant";
                case "Joystick": return "joystick";
                case "Gamepad": return "manette";
                case "Flight": return "manche";
                case "Supplemental": return "pedalier / accessoire";
                case "FirstPerson": return "manette";
                case "ControlDevice": case "Device": case "Remote": return "peripherique";
                default: return type == "" ? "peripherique" : type;
            }
        }

        Pad Open(DrinkPadInfo f)
        {
            object joy = null;
            try
            {
                joy = Activator.CreateInstance(_joyType, _di, f.Instance);
                var pad = new Pad { Info = f, Joystick = joy };
                // arriere-plan + non exclusif : lu meme quand le jeu a le focus, sans prendre le peripherique au jeu ni a SimHub
                try
                {
                    IntPtr h = Process.GetCurrentProcess().MainWindowHandle;
                    if (_setCoop != null && h != IntPtr.Zero) _setCoop.Invoke(joy, new object[] { h, Enum.Parse(_coopType, "Background, NonExclusive") });
                }
                catch (Exception) { }
                // buffer d'evenements (a regler AVANT Acquire)
                try
                {
                    var props = _properties != null ? _properties.GetValue(joy, null) : null;
                    var bs = props != null ? props.GetType().GetProperty("BufferSize") : null;
                    if (bs != null && _getBuffered != null) { bs.SetValue(props, 128, null); pad.Buffered = true; }
                }
                catch (Exception) { pad.Buffered = false; }
                try
                {
                    var caps = _caps != null ? _caps.GetValue(joy, null) : null;
                    if (caps != null)
                    {
                        f.Buttons = Convert.ToInt32(caps.GetType().GetProperty("ButtonCount").GetValue(caps, null));
                        f.Povs = Convert.ToInt32(caps.GetType().GetProperty("PovCount").GetValue(caps, null));
                    }
                    else { f.Buttons = 128; f.Povs = 4; }
                }
                catch (Exception) { f.Buttons = 128; f.Povs = 4; }
                _acquire.Invoke(joy, null);
                return pad;
            }
            catch (Exception ex)
            {
                SuiteLog.Info("Drink : « " + f.Name + " » illisible (" + Msg(ex) + ")");
                try { var d = joy as IDisposable; if (d != null) d.Dispose(); } catch (Exception) { }
                return null;
            }
        }

        void Release(Pad p)
        {
            try { if (_unacquire != null) _unacquire.Invoke(p.Joystick, null); } catch (Exception) { }
            try { var d = p.Joystick as IDisposable; if (d != null) d.Dispose(); } catch (Exception) { }
        }

        /// <summary>Un cycle de lecture : evenements bufferises (appuis memorises) puis etat courant. false = illisible.</summary>
        bool Read(Pad p)
        {
            try
            {
                try { _poll.Invoke(p.Joystick, null); }
                catch (Exception) { _acquire.Invoke(p.Joystick, null); _poll.Invoke(p.Joystick, null); p.Fresh = true; }
                if (p.Buffered)
                {
                    try
                    {
                        var updates = _getBuffered.Invoke(p.Joystick, null) as IEnumerable;
                        if (updates != null && !p.Fresh)
                            foreach (var u in updates)
                            {
                                var t = u.GetType();
                                p.Btn.ApplyUpdate(Convert.ToInt32(t.GetProperty("RawOffset").GetValue(u, null)), Convert.ToInt32(t.GetProperty("Value").GetValue(u, null)));
                            }
                    }
                    catch (Exception) { try { _acquire.Invoke(p.Joystick, null); } catch (Exception) { } }
                }
                var st = _getState.Invoke(p.Joystick, null);
                p.Btn.SetState(_buttons.GetValue(st, null) as bool[], _povs != null ? _povs.GetValue(st, null) as int[] : null);
                if (p.Fresh) { p.Btn.Baseline(); p.Fresh = false; }
                p.Errors = 0;
                return true;
            }
            catch (Exception)
            {
                if (++p.Errors == 50) RequestScan();                  // ~0,5 s sans reponse : debranche, on relance un balayage
                return false;
            }
        }

        // ---------------------------------------------------------------- apprentissage
        public void StartLearn(double now)
        {
            Learning = true; _learnUntil = now + 15;
            RequestScan();
            lock (_padLock) foreach (var p in _pads) p.Fresh = true;   // reference prise a la prochaine lecture : rien d'ancien ne compte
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
            if (Learning)
            {
                if (now > _learnUntil || KeyDown(0x1B)) { Learning = false; LearnCancelled(); return false; }
                lock (_padLock)
                    foreach (var p in _pads)
                    {
                        if (!Read(p)) continue;
                        int i = p.Btn.FirstNewPress();
                        p.Btn.EndCycle();
                        if (i < 0) continue;
                        Learning = false;
                        _active = p;
                        Learned(new DrinkBinding
                        {
                            Type = "gamepad", DeviceGuid = p.Info.Instance.ToString(), ProductGuid = p.Info.Product == Guid.Empty ? "" : p.Info.Product.ToString(),
                            DeviceName = p.Info.Name, Ordinal = p.Info.Ordinal, Button = i,
                        });
                        LastDown = true;                                    // le bouton est encore enfonce : pas de gorgee a l'apprentissage
                        return true;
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

            lock (_padLock)
            {
                int idx = DrinkPads.Match(b, _pads.Select(p => p.Info).ToList());
                Pad pad = idx >= 0 ? _pads[idx] : null;
                if (pad == null) { DeviceMissing = true; LastDown = false; _active = null; return false; }
                if (pad != _active) { pad.Fresh = true; _active = pad; }   // nouveau peripherique suivi : on vide son buffer (vieux appuis)
                if (!Read(pad))
                {
                    // lecture ratee : un raté isole ne relache pas le bouton (mode « tant que j'appuie ») ; ~0,5 s = debranche
                    if (pad.Errors >= 50) { DeviceMissing = true; LastDown = false; }
                    return LastDown;
                }
                LastDown = pad.Btn.Down(b.Button);
                pad.Btn.EndCycle();
            }
            return LastDown;
        }

        public void Dispose()
        {
            _run = false;
            try { _scanNow.Set(); } catch (Exception) { }
            try { if (_scanThread != null) _scanThread.Join(2000); } catch (Exception) { }
            lock (_padLock) { foreach (var p in _pads) Release(p); _pads.Clear(); _active = null; }
            try { var d = _di as IDisposable; if (d != null) d.Dispose(); } catch (Exception) { }
            _di = null;
        }
    }
}
