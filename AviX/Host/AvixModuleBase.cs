using System;
using GameReaderCommon;
using SimHub.Plugins;

namespace Avix.Suite
{
    /// <summary>
    /// Base commune des modules. Elle reprend LES MEMES NOMS que les extensions SimHub utilisees par les anciens plugins
    /// (AttachDelegate, AddAction, ReadCommonSettings, SaveCommonSettings, PluginManager) : le code d'origine des
    /// plugins reste donc tel quel, seuls "override" et CreateSettingsView() changent.
    /// </summary>
    public abstract class AvixModuleBase : IAvixModule
    {
        protected AvixModuleContext Context { get; private set; }
        public PluginManager PluginManager { get; set; }

        public abstract string Id { get; }
        public abstract string Title { get; }
        public abstract string Description { get; }
        public virtual bool IsPlaceholder { get { return false; } }
        /// <summary>Par defaut le type du module lui-meme : les classes gardent le nom de l'ancien plugin.</summary>
        public virtual Type LegacyType { get { return GetType(); } }
        public abstract string LegacyAssemblyName { get; }
        public bool Enabled { get; private set; }

        void IAvixModule.Init(AvixModuleContext context)
        {
            Context = context;
            PluginManager = context.PluginManager;
            Init(context.PluginManager);
            Enabled = true;
        }

        void IAvixModule.End()
        {
            Enabled = false;
            if (Context != null) End(PluginManager);
        }

        public abstract void Init(PluginManager pluginManager);
        public abstract void End(PluginManager pluginManager);
        public abstract void DataUpdate(PluginManager pluginManager, ref GameData data);
        public abstract System.Windows.Controls.Control CreateSettingsView();

        // ---------------------------------------------------------------- memes noms que les extensions SimHub
        /// <summary>Propriete : [AvixButtonBoxPlugin.nom] (historique) et/ou [AviX.&lt;Id&gt;.nom] selon le reglage.</summary>
        public void AttachDelegate<T>(string name, Func<T> valueProvider) { Context.AttachDelegate(name, valueProvider); }
        public void AddAction(string name, Action<PluginManager, string> action) { Context.AddAction(name, action); }
        /// <summary>
        /// Forme "appui / relache" de l'extension SimHub (utilisee par le LMU Dash Switcher : relache vide).
        /// La suite declare l'action sur l'APPUI (comme la forme a 1 action) ; "released" n'est pas branche :
        /// ne l'utiliser que si la relache ne fait rien (c'est le cas des modules actuels).
        /// </summary>
        public void AddAction(string name, Action<PluginManager, string> pressed, Action<PluginManager, string> released) { Context.AddAction(name, pressed); }
        /// <summary>Reglages du module, avec reprise automatique de l'ancien fichier du plugin separe au premier lancement.</summary>
        public T ReadCommonSettings<T>(string name, Func<T> defaultValue) where T : class { return Context.ReadSettings(name, defaultValue); }
        public void SaveCommonSettings<T>(string name, T value) { Context.SaveSettings(name, value); }
    }
}
