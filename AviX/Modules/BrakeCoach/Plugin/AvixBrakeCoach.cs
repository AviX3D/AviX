// Couche plugin SimHub. Signatures confirmees d'apres :
//   https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
//   (IPlugin, IDataPlugin, IWPFSettingsV2, [PluginName/Author/Description], Init/End/DataUpdate,
//    AttachDelegate, AddAction, ReadCommonSettings, SaveCommonSettings, GetWPFSettingsControl, PictureIcon, LeftMenuTitle)
//   https://github.com/jackhumbert/simhub-jackdash/blob/aa45a8446333461a684677f1a7caf04d12bb924e/CornerSpeedPlugin.cs
//   (AttachDelegate(name:, valueProvider:), ReadCommonSettings(cle, () => ...), SaveCommonSettings(cle, obj))
//   Prefixe des proprietes = nom du plugin (classe + [PluginName] identiques ici : "AvixBrakeCoach") :
//   https://github.com/jtexp/SimhubPluginMiniSectors  (README : [Minisectors].XXX avec [PluginName("Minisectors")])
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.BrakeCoach.Core;
using Avix.Suite;

namespace Avix.BrakeCoach
{
    // AviX : MODULE de la suite (AvixModuleBase) et non plus plugin separe. Le nom de classe "AvixBrakeCoach" est garde :
    // prefixe historique [AvixBrakeCoach.xxx] et ancien fichier PluginsData\Common\AvixBrakeCoach.AvixBrakeCoachSettings.json.
    // Les references restent dans PluginsData\AvixBrakeCoach (meme dossier qu'avant).
    public class AvixBrakeCoach : AvixModuleBase
    {
        const string SettingsKey = "AvixBrakeCoachSettings";

        public CoachSettings Settings;
        public CoachEngine Engine;
        public ReferenceStore Store;
        public override string Id { get { return "BrakeCoach"; } }
        public override string Title { get { return "Brake Coach"; } }
        public override string Description { get { return "Coach de freinage : compare ton point de freinage à ta référence et expose des couleurs de LED."; } }
        public override string LegacyAssemblyName { get { return "AvixBrakeCoach"; } }

        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly object _ioLock = new object();
        string _ctxKey = "\u0001";
        int _errCount;
        string _lastMessage = "";

        // (icone et titre de menu : fournis par AviX)
        public override System.Windows.Controls.Control CreateSettingsView()
        {
            return new SettingsView(this);
        }

        public string StatusMessage { get { return _lastMessage; } }

        public override void Init(PluginManager pluginManager)
        {
            SimHub.Logging.Current.Info("AvixBrakeCoach : demarrage");
            Settings = this.ReadCommonSettings<CoachSettings>(SettingsKey, () => new CoachSettings());
            if (Settings == null) Settings = new CoachSettings();
            Settings.Sanitize();
            Store = new ReferenceStore(SimHubAdapter.GetDataFolder());
            Engine = new CoachEngine(Settings);
            Engine.ReferenceChanged += OnReferenceChanged;

            // ----- proprietes (evaluees a la demande, lecture d'un instantane immutable : sans verrou)
            this.AttachDelegate("TimeToBrake", () => Engine.Output.TimeToBrake);
            this.AttachDelegate("DistanceToBrake", () => Engine.Output.DistanceToBrake);
            this.AttachDelegate("Progress", () => Engine.Output.Progress);
            this.AttachDelegate("Active", () => Engine.Output.Active);
            this.AttachDelegate("NextBrakeIndex", () => Engine.Output.NextBrakeIndex);
            this.AttachDelegate("ReferenceLoaded", () => Engine.Output.ReferenceLoaded);
            this.AttachDelegate("ReferenceLapTime", () => Engine.Output.ReferenceLapTime);
            this.AttachDelegate("LastResult", () => (object)Engine.Output.LastResult);
            this.AttachDelegate("LastErrorMeters", () => (object)Engine.Output.LastErrorMeters);
            this.AttachDelegate("Phase", () => (int)Engine.Output.Phase);
            this.AttachDelegate("PhaseName", () => Engine.Output.Phase.ToString());
            this.AttachDelegate("PointCount", () => Engine.Output.PointCount);
            this.AttachDelegate("Enabled", () => Settings.Enabled);
            this.AttachDelegate("Status", () => Engine.Output.Status);
            for (int i = 0; i < LedMapper.LedCount; i++)
            {
                int k = i; // capture
                this.AttachDelegate("Led" + (k + 1).ToString("00") + "Color", () => LedColor(k));
            }

            // ----- actions mappables a un bouton (Controles et evenements)
            this.AddAction("ResetReference", (a, b) => ResetReference());
            this.AddAction("ToggleEnabled", (a, b) => { Settings.Enabled = !Settings.Enabled; SaveSettings(); });
        }

        string LedColor(int index)
        {
            var leds = Engine.Output.Leds;
            return (leds != null && index < leds.Length && leds[index] != null) ? leds[index] : "#000000";
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                SimHubAdapter.Context ctx;
                Frame f = SimHubAdapter.ReadFrame(data, _clock.Elapsed.TotalSeconds, out ctx);
                if (f.Valid && ctx.Key != _ctxKey) ChangeContext(ctx);
                Engine.Update(f);
            }
            catch (Exception ex)
            {
                if (_errCount++ < 5) SimHub.Logging.Current.Error("AvixBrakeCoach DataUpdate : " + ex);
            }
        }

        void ChangeContext(SimHubAdapter.Context ctx)
        {
            _ctxKey = ctx.Key;
            ReferenceLap r = null;
            lock (_ioLock) { Store.TryLoad(ctx.Game, ctx.Track, ctx.Car, out r); }
            Engine.SetContext(ctx.Game, ctx.Track, ctx.Car, r);
            _lastMessage = r != null ? "Reference chargee (" + r.Points.Count + " points)" : "Aucune reference pour cette combinaison";
            SimHub.Logging.Current.Info("AvixBrakeCoach : contexte " + ctx.Key + " -> " + _lastMessage);
        }

        void OnReferenceChanged(ReferenceLap r)
        {
            // sauvegarde hors du thread de donnees
            string game = Engine.Game, track = Engine.Track, car = Engine.Car;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    lock (_ioLock)
                    {
                        if (r == null) Store.Delete(game, track, car); else Store.Save(r);
                    }
                    _lastMessage = r == null ? "Reference supprimee" : "Reference enregistree (" + r.Points.Count + " points, " + Fmt.Inv(r.LapTimeSeconds, "0.000") + " s)";
                }
                catch (Exception ex) { _lastMessage = "Erreur de sauvegarde : " + ex.Message; }
            });
        }

        // ---------------- operations appelees par l'UI et par les actions

        public void ResetReference() { Engine.ResetReference(); }

        public void SaveSettings() { try { this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SimHub.Logging.Current.Error("AvixBrakeCoach sauvegarde reglages : " + ex.Message); } }

        public string ExportReference(string path)
        {
            var r = Engine.Reference;
            if (r == null) return "Aucune reference a exporter.";
            try { ReferenceStore.WriteFile(path, r); return "Exporte : " + path; }
            catch (Exception ex) { return "Echec de l'export : " + ex.Message; }
        }

        public string ImportReference(string path)
        {
            ReferenceLap r; string err;
            if (!ReferenceStore.TryReadFile(path, out r, out err)) return "Import refuse : " + err;
            try
            {
                lock (_ioLock) { Store.Save(r); }   // range sous sa propre cle jeu/circuit/voiture
            }
            catch (Exception ex) { return "Import : ecriture impossible : " + ex.Message; }
            bool same = r.Game == Engine.Game && r.Track == Engine.Track && r.Car == Engine.Car;
            if (same) { Engine.SetReference(r); return "Reference importee et active (" + r.Points.Count + " points)."; }
            return "Reference importee pour " + r.Game + " / " + r.Track + " / " + r.Car + " : elle se chargera quand cette combinaison sera en piste.";
        }

        public override void End(PluginManager pluginManager)
        {
            SaveSettings();
        }
    }
}
