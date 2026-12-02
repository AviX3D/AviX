using System;
using GameReaderCommon;
using SimHub.Plugins;

namespace Avix.Suite
{
    public enum ModuleState { Stopped, Running, Faulted, BlockedByLegacy, Placeholder }

    /// <summary>
    /// Enveloppe d'un module : demarrage / arret / trames, chaque appel protege.
    /// Une erreur dans un module est journalisee et n'arrete JAMAIS les autres modules ni SimHub.
    /// </summary>
    public sealed class ModuleHost
    {
        readonly object _gate = new object();
        int _errors;

        public ModuleHost(IAvixModule module)
        {
            Module = module;
            State = module.IsPlaceholder ? ModuleState.Placeholder : ModuleState.Stopped;
        }

        public IAvixModule Module { get; private set; }
        public ModuleState State { get; private set; }
        public string LastError { get; private set; }
        public string LegacyDetail { get; internal set; }
        public int ErrorCount { get { return _errors; } }

        public bool Start(AvixModuleContext ctx)
        {
            if (Module.IsPlaceholder) return false;
            lock (_gate)
            {
                if (State == ModuleState.Running) return true;
                try
                {
                    Module.Init(ctx);
                    State = ModuleState.Running;
                    LastError = null;
                    SuiteLog.Info(Module.Title + " demarre");
                    return true;
                }
                catch (Exception ex)
                {
                    State = ModuleState.Faulted;
                    LastError = "demarrage : " + ex.Message;
                    SuiteLog.Error(Module.Title + " : echec du demarrage : " + ex);
                    try { Module.End(); } catch (Exception) { }     // libere ce qui a deja ete ouvert (thread, port)
                    return false;
                }
            }
        }

        public void Stop()
        {
            lock (_gate)
            {
                if (State != ModuleState.Running) return;
                try { Module.End(); }
                catch (Exception ex) { LastError = "arret : " + ex.Message; SuiteLog.Error(Module.Title + " : erreur a l'arret : " + ex); }
                State = ModuleState.Stopped;
                SuiteLog.Info(Module.Title + " arrete");
            }
        }

        internal void Block(string detail)
        {
            lock (_gate) { if (State != ModuleState.Running) { State = ModuleState.BlockedByLegacy; LegacyDetail = detail; } }
        }

        internal void Unblock()
        {
            lock (_gate) { if (State == ModuleState.BlockedByLegacy) State = ModuleState.Stopped; }
        }

        public void DataUpdate(PluginManager pm, ref GameData data)
        {
            if (State != ModuleState.Running) return;   // lecture sans verrou : au pire une trame de plus ou de moins
            lock (_gate)
            {
                if (State != ModuleState.Running) return;
                try { Module.DataUpdate(pm, ref data); }
                catch (Exception ex)
                {
                    int n = ++_errors;
                    LastError = "trame : " + ex.Message;
                    if (n <= 5 || n % 1000 == 0) SuiteLog.Error(Module.Title + " : erreur n°" + n + " pendant DataUpdate : " + ex);
                }
            }
        }

        public string StatusText
        {
            get
            {
                switch (State)
                {
                    case ModuleState.Running: return _errors > 0 ? "En marche (" + _errors + " erreur(s), voir le journal SimHub)" : "En marche";
                    case ModuleState.Faulted: return "Erreur : " + LastError;
                    case ModuleState.BlockedByLegacy: return "En pause : ancien plugin encore installé (" + LegacyDetail + ")";
                    case ModuleState.Placeholder: return "Bientôt disponible";
                    default: return "Désactivé";
                }
            }
        }
    }
}
