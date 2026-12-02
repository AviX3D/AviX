// Couche plugin SimHub. Signatures confirmees d'apres :
//   https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
//   (IPlugin, IDataPlugin, IWPFSettingsV2, [PluginName/Author/Description], Init/End/DataUpdate,
//    AttachDelegate, AddAction, ReadCommonSettings, SaveCommonSettings, GetWPFSettingsControl, PictureIcon, LeftMenuTitle)
//   https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//   Prefixe des proprietes = nom du plugin ("AvixTrackMap").
using System;
using System.Diagnostics;
using System.Net;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.TrackMap.Core;
using Avix.Suite;

namespace Avix.TrackMap
{
    // AviX : MODULE de la suite (AvixModuleBase) et non plus plugin separe. Le nom de classe "AvixTrackMap" est garde :
    // prefixe historique [AvixTrackMap.xxx] et ancien fichier PluginsData\Common\AvixTrackMap.AvixTrackMapSettings.json.
    // Les traces restent dans PluginsData\AvixTrackMap (meme dossier qu'avant). Protocole ecran (SPEC.md par. 3) inchange.
    public class AvixTrackMap : AvixModuleBase
    {
        const string SettingsKey = "AvixTrackMapSettings";

        public PluginSettings Settings;
        public TrackMapEngine Engine;
        public DeviceLink Link;
        public override string Id { get { return "TrackMap"; } }
        public override string Title { get { return "Track Map"; } }
        public override string Description { get { return "Écran LED 64×64 : apprend le tracé du circuit et affiche pilote, rival et voitures (Wi-Fi ou USB)."; } }
        public override string LegacyAssemblyName { get { return "AvixTrackMap"; } }

        readonly Stopwatch _clock = Stopwatch.StartNew();
        int _errCount;

        // (icone et titre de menu : fournis par AviX)
        public override System.Windows.Controls.Control CreateSettingsView()
        {
            return new SettingsView(this);
        }

        public override void Init(PluginManager pluginManager)
        {
            SimHub.Logging.Current.Info("AvixTrackMap : demarrage");
            Settings = this.ReadCommonSettings<PluginSettings>(SettingsKey, () => new PluginSettings());
            if (Settings == null) Settings = new PluginSettings();
            Settings.Sanitize();

            var store = new TrackStore(SimHubAdapter.GetDataFolder());
            Link = new DeviceLink(CreateTransport);
            Link.Log = m => SimHub.Logging.Current.Info("AvixTrackMap : " + m);
            Engine = new TrackMapEngine(Settings, store, Link);
            Engine.NowMs = () => _clock.Elapsed.TotalMilliseconds;
            Engine.Log = m => SimHub.Logging.Current.Info("AvixTrackMap : " + m);
            Engine.SettingsDirty = SaveSettings;
            Link.Start();

            // ----- proprietes SimHub (instantanes, sans verrou)
            this.AttachDelegate("Connected", () => Link.GetStatus().State == LinkState.Connected);
            this.AttachDelegate("DeviceName", () => Link.GetStatus().DeviceName);
            this.AttachDelegate("TrackLoaded", () => Engine.CurrentTrack != null);
            this.AttachDelegate("TrackPoints", () => { var t = Engine.CurrentTrack; return t == null ? 0 : t.PointCount; });
            this.AttachDelegate("LearnState", () => Engine.Learner.State.ToString());
            this.AttachDelegate("Status", () => Engine.StatusText);
            this.AttachDelegate("FramesSent", () => Link.GetStatus().FramesSent);

            // ----- actions mappables a un bouton
            this.AddAction("RelearnTrack", (a, b) => Engine.Relearn());
            this.AddAction("RotateTrack90", (a, b) => { var t = Engine.CurrentTrack; if (t != null) Engine.SetOrientation(t.QuarterTurns + 1, t.Mirror); });
            this.AddAction("MirrorTrack", (a, b) => { var t = Engine.CurrentTrack; if (t != null) Engine.SetOrientation(t.QuarterTurns, !t.Mirror); });
            this.AddAction("TestScreen", (a, b) => Link.RequestTest());
        }

        static ITransport CreateTransport(LinkConfig c)
        {
            if (c.Mode == ConnMode.SerialPort) return new SerialTransport(c.Com);
            IPEndPoint target = null;
            if (c.Mode == ConnMode.ManualIp)
            {
                IPAddress ip;
                if (!IPAddress.TryParse((c.Ip ?? "").Trim(), out ip)) throw new InvalidOperationException("adresse IP invalide : \"" + c.Ip + "\"");
                target = new IPEndPoint(ip, Proto.UdpDevicePort);
            }
            return new UdpTransport(target, Proto.UdpDevicePort, Proto.UdpHelloPort);
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                Engine.Update(SimHubAdapter.Read(data, _clock.Elapsed.TotalMilliseconds));
            }
            catch (Exception ex)
            {
                if (_errCount++ < 5) SimHub.Logging.Current.Error("AvixTrackMap DataUpdate : " + ex);
            }
        }

        public void SaveSettings()
        {
            try { lock (Settings) { this.SaveCommonSettings(SettingsKey, Settings); } }
            catch (Exception ex) { SimHub.Logging.Current.Error("AvixTrackMap sauvegarde reglages : " + ex.Message); }
        }

        /// <summary>Appele par l'ecran de reglages apres une modification.</summary>
        public void ApplyAndSave()
        {
            Engine.ApplySettings();
            SaveSettings();
        }

        public override void End(PluginManager pluginManager)
        {
            SaveSettings();
            try { Link.Dispose(); } catch (Exception) { }
        }
    }
}
