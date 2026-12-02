// Module "AVIX LED Dash" : calcule la couleur de chaque LED des dashboards AVIX (VoCore 4 a 10 pouces).
// Sortie : AviX.DashLeds.Led01Color ... Led64Color ("#RRGGBB", "#000000" au-dela du nombre de LED du preset),
//          Phase (0 eteint, 1 repos, 2 demarrage, 3 course, 4 limiteur), PhaseName, ShiftPercent (0-100), LedCount, Actif (texte des effets).
// Actions : ToggleLeds, PlayStartup.
using System;
using System.Diagnostics;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;
using Avix.DashLeds.Core;

namespace Avix.DashLeds
{
    public class AvixDashLeds : AvixModuleBase
    {
        const string SettingsKey = "Settings";
        public DashSettings Settings;
        public DashEngine Engine;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        int _errCount;

        public override string Id { get { return "DashLeds"; } }
        public override string Title { get { return "LED Dash"; } }
        public override string Description { get { return "Couleur de chaque LED des dashboards AVIX : shift-lights, drapeaux, limiteur, carburant, animation de démarrage."; } }
        public override Type LegacyType { get { return null; } }
        public override string LegacyAssemblyName { get { return null; } }
        public double Now { get { return _clock.Elapsed.TotalSeconds; } }

        public override System.Windows.Controls.Control CreateSettingsView() { return new DashLedsSettingsView(this); }

        public override void Init(PluginManager pluginManager)
        {
            Settings = this.ReadCommonSettings<DashSettings>(SettingsKey, () => new DashSettings());
            if (Settings == null) Settings = new DashSettings();
            Settings.Sanitize();
            Engine = new DashEngine(Settings);

            for (int i = 0; i < LedLayout.MaxLeds; i++)
            {
                int k = i;
                this.AttachDelegate("Led" + (k + 1).ToString("00") + "Color", () => LedColor(k));
            }
            this.AttachDelegate("Phase", () => (int)Engine.Output.Phase);
            this.AttachDelegate("PhaseName", () => Engine.Output.Phase.ToString());
            this.AttachDelegate("ShiftPercent", () => Engine.Output.ShiftPercent);
            this.AttachDelegate("LedCount", () => Engine.Layout.Total);
            this.AttachDelegate("Actif", () => Engine.Output.Active);
            this.AddAction("ToggleLeds", (a, b) => { Settings.Enabled = !Settings.Enabled; Save(); });
            this.AddAction("PlayStartup", (a, b) => Engine.PlayStartup(Now));
        }

        string LedColor(int index)
        {
            var c = Engine.Output.Colors;
            return (c != null && index < c.Length && c[index] != null) ? c[index] : "#000000";
        }

        public override void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try { Engine.Update(DashAdapter.Read(data, pluginManager, Now)); }
            catch (Exception ex) { if (_errCount++ < 5) SimHub.Logging.Current.Error("AVIX LED Dash DataUpdate : " + ex); }
        }

        public void Save() { try { this.SaveCommonSettings(SettingsKey, Settings); } catch (Exception ex) { SimHub.Logging.Current.Error("AVIX LED Dash reglages : " + ex.Message); } }
        public override void End(PluginManager pluginManager) { Save(); }
    }
}
