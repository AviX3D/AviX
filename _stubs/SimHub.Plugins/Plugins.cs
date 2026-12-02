// STUB DE VERIFICATION UNIQUEMENT (jamais copie dans SimHub). Signatures reproduites d'apres des usages publics confirmes :
//  - https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs  (IPlugin, IDataPlugin, IWPFSettingsV2, attributs,
//    extensions AttachDelegate / AddAction / ReadCommonSettings / SaveCommonSettings / ToIcon)
//  - https://github.com/derrickmoeller/PostItNoteRacing  PostItNoteRacing.Plugin/PostItNoteRacing.cs :
//      PluginManager.AttachDelegate(propertyName, typeof(PostItNoteRacing), valueProvider)   (valueProvider : Func<T>)
//      PluginManager.AddProperty(propertyName, typeof(PostItNoteRacing), defaultValue)
//  - https://github.com/sjdawson/TruckSimulatorPlugin  TruckSimulatorPlugin.cs :
//      PluginManager.AddAction(ActionName, GetType(), ActionBody)   (ActionBody : Action<PluginManager, string>)
//      et la doc de ce plugin montre la propriete "TruckSimulatorPlugin.Engine.Starting" alors que [PluginName("Truck Simulator Plugin")]
//      => le prefixe affiche par SimHub = NOM DU TYPE passe en parametre (pas le PluginName).
//  - https://github.com/viper4gh/SimHub-Plugin-CalcLngWheelSlip : pluginManager.AddProperty / AddAction(nom, this.GetType(), ...)
//  - Le plugin AVIX Button Box (teste chez le client) : propriete affichee [AvixButtonBoxPlugin.B01_Couleur] avec this.AttachDelegate.
//
// Ce stub est FONCTIONNEL pour les tests (mono) : il enregistre les proprietes "NomDuType.nom" et REFUSE les doublons
// (comportement reel de SimHub en cas de doublon : inconnu -> on teste le cas le plus strict).
// ReadCommonSettings/SaveCommonSettings : <BaseDirectory>\PluginsData\Common\<NomDuType>.<cle>.json  (emplacement deduit
// de fichiers SimHub reels du type "PluginsData\Common\IRacingExtraProperties.pitExitTrkPct.json" : A VERIFIER).
using System;
using System.Collections.Generic;
using System.IO;
using GameReaderCommon;
using System.Windows.Media;
namespace SimHub.Plugins
{
    public class PluginManager
    {
        // ----- partie "test" (n'existe pas dans le vrai SimHub)
        public readonly Dictionary<string, Func<object>> Properties = new Dictionary<string, Func<object>>();
        public readonly Dictionary<string, Action<PluginManager, string>> Actions = new Dictionary<string, Action<PluginManager, string>>();
        public readonly Dictionary<string, object> GameProperties = new Dictionary<string, object>();
        public Func<Type, bool> RejectType;   // pour simuler un SimHub qui refuserait un Type porteur

        public object GetPropertyValue(string propertyName)
        {
            object v; if (GameProperties.TryGetValue(propertyName, out v)) return v;
            Func<object> f; return Properties.TryGetValue(propertyName, out f) ? f() : null;
        }

        public void AttachDelegate<T>(string propertyName, Type pluginType, Func<T> valueProvider)
        {
            if (RejectType != null && RejectType(pluginType)) throw new InvalidOperationException("type refuse : " + pluginType.Name);
            string full = pluginType.Name + "." + propertyName;
            if (Properties.ContainsKey(full)) throw new InvalidOperationException("propriete deja declaree : " + full);
            Properties[full] = () => valueProvider();
        }

        public void AddProperty(string propertyName, Type pluginType, object defaultValue)
        {
            AttachDelegate(propertyName, pluginType, () => defaultValue);
        }

        public void AddAction(string actionName, Type pluginType, Action<PluginManager, string> actionStart)
        {
            if (RejectType != null && RejectType(pluginType)) throw new InvalidOperationException("type refuse : " + pluginType.Name);
            string full = pluginType.Name + "." + actionName;
            if (Actions.ContainsKey(full)) throw new InvalidOperationException("action deja declaree : " + full);
            Actions[full] = actionStart;
        }

        public void TriggerAction(string fullName) { Actions[fullName](this, fullName); }   // test seulement

        // ----- membres utilises par le plugin AVIX LMU Dash Switcher v1.4.0 (publie, tourne chez le client)
        public readonly List<SimHub.Plugins.Devices.DeviceInstance> Devices = new List<SimHub.Plugins.Devices.DeviceInstance>();   // test
        public IEnumerable<SimHub.Plugins.Devices.DeviceInstance> GetAllDevices(bool onlyEnabled) { return Devices; }
        public ToastManager ToastManager { get; } = new ToastManager();
        public GameData Status { get; set; }
    }

    public class ToastManager { public readonly List<string> Shown = new List<string>(); public void ShowInformation(string message) { Shown.Add(message); } }

    public interface IPlugin { PluginManager PluginManager { get; set; } void Init(PluginManager pluginManager); void End(PluginManager pluginManager); }
    public interface IDataPlugin { void DataUpdate(PluginManager pluginManager, ref GameData data); }
    public interface IWPFSettings { System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager); }
    public interface IWPFSettingsV2 : IWPFSettings
    {
        ImageSource PictureIcon { get; }
        string LeftMenuTitle { get; }
    }
    [AttributeUsage(AttributeTargets.Class)] public class PluginDescriptionAttribute : Attribute { public PluginDescriptionAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Class)] public class PluginAuthorAttribute : Attribute { public PluginAuthorAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Class)] public class PluginNameAttribute : Attribute { public PluginNameAttribute(string s) { } }

    public static class PluginExtensions
    {
        public static string CommonSettingsFolder()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "Common");
        }
        public static void AttachDelegate<T>(this IPlugin plugin, string name, Func<T> valueProvider)
        {
            plugin.PluginManager.AttachDelegate(name, plugin.GetType(), valueProvider);
        }
        public static void AddAction(this IPlugin plugin, string name, Action<PluginManager, string> action)
        {
            plugin.PluginManager.AddAction(name, plugin.GetType(), action);
        }
        public static T ReadCommonSettings<T>(this IPlugin plugin, string name, Func<T> defaultValue)
        {
            string p = Path.Combine(CommonSettingsFolder(), plugin.GetType().Name + "." + name + ".json");
            if (!File.Exists(p)) return defaultValue();
            return Newtonsoft.Json.JsonConvert.DeserializeObject<T>(File.ReadAllText(p));
        }
        public static void SaveCommonSettings<T>(this IPlugin plugin, string name, T value)
        {
            Directory.CreateDirectory(CommonSettingsFolder());
            string p = Path.Combine(CommonSettingsFolder(), plugin.GetType().Name + "." + name + ".json");
            File.WriteAllText(p, Newtonsoft.Json.JsonConvert.SerializeObject(value, Newtonsoft.Json.Formatting.Indented));
        }
        public static ImageSource ToIcon(this IPlugin plugin, System.Drawing.Bitmap bitmap) { return null; }
    }
}

// ----- types SimHub utilises par AVIX LMU Dash Switcher (DashApplier.cs) : formes reprises de son code publie
namespace SimHub.Plugins.Devices
{
    public class DeviceInstance
    {
        public string MainDisplayName { get; set; }
        public string InstanceId { get; set; }
        public virtual IEnumerable<DeviceInstance> GetInstances() { return new[] { this }; }
    }
}
namespace SimHub.Plugins.OutputPlugins.GraphicalDash
{
    public class DashboardSelection { public string Dashboard { get; set; } }
    public class GraphicalDashItem { public string Code { get; set; } public void ReloadEverywhere() { } }
    public class GraphicalDashSettings { public List<GraphicalDashItem> Items { get; } = new List<GraphicalDashItem>(); public void RefreshList() { } }
    public class GraphicalDashPlugin
    {
        public static GraphicalDashSettings TestSettings;   // test
        public static GraphicalDashSettings GetSettings() { return TestSettings; }
    }
}
namespace SimHub.Plugins.OutputPlugins.GraphicalDash.DashPlaylist
{
    public class PlaylistItem { public DashboardSelection DashboardSelection { get; } = new DashboardSelection(); }
    public class CarSelection
    {
        public CarSelection() { }
        public CarSelection(GameReaderCommon.GameSettings.Car.CarSettings carSettings) { }
        public string CarId { get; private set; }
        public string CarName { get; private set; }
    }
    public class CarDash { public List<CarSelection> Cars { get; } = new List<CarSelection>(); public List<PlaylistItem> Items { get; } = new List<PlaylistItem>(); }
    public class GameDashPlaylist { public List<CarDash> CarDashes { get; } = new List<CarDash>(); }
    public class DashPlaylistSettings
    {
        public string CurrentGameCode { get; set; }
        public GameDashPlaylist CurrentGamePlaylist { get; set; }
        public Dictionary<string, GameDashPlaylist> GamePlaylists { get; } = new Dictionary<string, GameDashPlaylist>();
    }
    public class DashPlaylistManager { public DashPlaylistSettings DashPlaylistSettings { get; set; } }
}
