using System;
using SimHub.Plugins;

namespace Avix.Suite
{
    /// <summary>Ce que la suite donne a un module : enregistrement des proprietes/actions, reglages, journal.</summary>
    public sealed class AvixModuleContext
    {
        readonly AviX _suite;
        readonly IAvixModule _module;
        readonly bool _forceMigration;

        internal AvixModuleContext(AviX suite, IAvixModule module, bool forceMigration)
        {
            _suite = suite; _module = module; _forceMigration = forceMigration;
        }

        public PluginManager PluginManager { get { return _suite.PluginManager; } }

        public void AttachDelegate<T>(string name, Func<T> valueProvider)
        {
            _suite.Registry.AttachDelegate(_module, name, valueProvider);
        }

        public void AddAction(string name, Action<PluginManager, string> action)
        {
            _suite.Registry.AddAction(_module, name, action);
        }

        /// <summary>
        /// Nom complet sous lequel la propriete "name" est REELLEMENT publiee (a mettre dans une formule de dashboard) :
        /// l'ancien nom "&lt;ClasseHistorique&gt;.name" s'il est publie, sinon "AviX.&lt;Id&gt;.name".
        /// A appeler apres AttachDelegate(name, ...).
        /// </summary>
        public string PublishedName(string name)
        {
            return _suite.Registry.PublishedName(_module, name);
        }

        public T ReadSettings<T>(string key, Func<T> defaultValue) where T : class
        {
            return _suite.ReadModuleSettings(_module, key, defaultValue, _forceMigration);
        }

        public void SaveSettings<T>(string key, T value)
        {
            _suite.SaveModuleSettings(_module, key, value);
        }

        public void Log(string message) { SuiteLog.Info(_module.Title + " : " + message); }
        public void LogError(string message) { SuiteLog.Error(_module.Title + " : " + message); }
    }
}
