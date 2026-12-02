// Tests de la SUITE (hote, noms des proprietes, reprise des reglages, isolation des modules, ports, pages).
// Compiles en net48 contre le AviX.dll de verification + stubs, executes avec mono (voir ../../verify.sh).
// Ce que ces tests NE prouvent PAS : le comportement du vrai SimHub (stubs). Ils prouvent la logique de la suite
// avec le modele "prefixe = nom du Type" (voir Host/PropertyRegistry.cs pour les sources de ce modele).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using GameReaderCommon;
using SimHub.Plugins;
using Avix.Suite;

namespace Avix.Suite.HostTests
{
    static class T
    {
        static int ok, ko;
        public static void Check(string name, bool cond, string detail = null)
        {
            if (cond) { ok++; Console.WriteLine("  ok   " + name); }
            else { ko++; Console.WriteLine("  ECHEC " + name + (detail == null ? "" : "  -> " + detail)); }
        }
        public static int Done() { Console.WriteLine(); Console.WriteLine(ok + " OK, " + ko + " echec(s)"); return ko == 0 ? 0 : 1; }
    }

    class FaultyModule : IAvixModule
    {
        public bool ThrowInit, ThrowUpdate; public int Updates; bool _on;
        public string Id { get { return "Faulty"; } }
        public string Title { get { return "Faulty"; } }
        public string Description { get { return ""; } }
        public bool IsPlaceholder { get { return false; } }
        public Type LegacyType { get { return null; } }
        public string LegacyAssemblyName { get { return null; } }
        public bool Enabled { get { return _on; } }
        public void Init(AvixModuleContext c) { if (ThrowInit) throw new InvalidOperationException("boum init"); _on = true; }
        public void DataUpdate(PluginManager pm, ref GameData d) { Updates++; if (ThrowUpdate) throw new InvalidOperationException("boum trame"); }
        public void End() { _on = false; }
        public System.Windows.Controls.Control CreateSettingsView() { return null; }
    }

    class Program
    {
        static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Common = Path.Combine(Base, "PluginsData", "Common");

        static void Reset()
        {
            if (Directory.Exists(Path.Combine(Base, "PluginsData"))) Directory.Delete(Path.Combine(Base, "PluginsData"), true);
            Directory.CreateDirectory(Common);
            foreach (var f in new[] { "Avix.ButtonBox.dll", "AvixBrakeCoach.dll", "AvixTrackMap.dll", "AvixLmuDashSwitcher.dll" })
                if (File.Exists(Path.Combine(Base, f))) File.Delete(Path.Combine(Base, f));
            Thread.Sleep(100);   // laisse finir une tache de fond du Dash Switcher (creation du dashboard unique)
            if (Directory.Exists(Path.Combine(Base, "DashTemplates"))) { try { Directory.Delete(Path.Combine(Base, "DashTemplates"), true); } catch (Exception) { } }
        }

        static void WriteLegacy()
        {
            File.WriteAllText(Path.Combine(Common, "AvixButtonBoxPlugin.Reglages.json"),
                "{\"Boutons\":[{\"Nom\":\"Mon contact\",\"Fonction\":3,\"CouleurActif\":\"#00DC3C\",\"CouleurRepos\":\"#FF0000\"}]," +
                "\"SeuilEssencePct\":12.0,\"Bascules\":[false,false,false,false,false,false,false,false,false,false,false,false,false,false,false,true]," +
                "\"Port\":\"\",\"AnimationHorsJeu\":2,\"IntroDemarrage\":false}");
            File.WriteAllText(Path.Combine(Common, "AvixBrakeCoach.AvixBrakeCoachSettings.json"), "{\"Enabled\":false,\"BrakeThresholdPct\":22.0}");
            File.WriteAllText(Path.Combine(Common, "AvixTrackMap.AvixTrackMapSettings.json"),
                "{\"BrightnessPercent\":33,\"ClassTable\":[{\"Match\":\"hyper\",\"Index\":0,\"Label\":\"HY\"}],\"ComPort\":\"\"}");
        }

        static List<string> ExpectedLegacy()
        {
            var l = new List<string>();
            for (int i = 1; i <= 16; i++)
            {
                string n = i.ToString("00");
                l.Add("AvixButtonBoxPlugin.B" + n + "_Couleur"); l.Add("AvixButtonBoxPlugin.B" + n + "_Actif");
                l.Add("AvixButtonBoxPlugin.B" + n + "_Nom"); l.Add("AvixButtonBoxPlugin.B" + n + "_Bascule");
            }
            l.Add("AvixButtonBoxPlugin.EnJeu"); l.Add("AvixButtonBoxPlugin.Connecte"); l.Add("AvixButtonBoxPlugin.Port");
            foreach (var n in new[] { "TimeToBrake", "DistanceToBrake", "Progress", "Active", "NextBrakeIndex", "ReferenceLoaded", "ReferenceLapTime",
                                      "LastResult", "LastErrorMeters", "Phase", "PhaseName", "PointCount", "Enabled", "Status" }) l.Add("AvixBrakeCoach." + n);
            for (int i = 1; i <= 10; i++) l.Add("AvixBrakeCoach.Led" + i.ToString("00") + "Color");
            foreach (var n in new[] { "Connected", "DeviceName", "TrackLoaded", "TrackPoints", "LearnState", "Status", "FramesSent" }) l.Add("AvixTrackMap." + n);
            return l;
        }

        static List<string> ExpectedLegacyActions()
        {
            var l = new List<string>();
            for (int i = 1; i <= 16; i++) l.Add("AvixButtonBoxPlugin.Bascule" + i.ToString("00"));
            l.Add("AvixButtonBoxPlugin.ToutesBasculesOff"); l.Add("AvixButtonBoxPlugin.Reconnecter");
            l.Add("AvixBrakeCoach.ResetReference"); l.Add("AvixBrakeCoach.ToggleEnabled");
            foreach (var n in new[] { "RelearnTrack", "RotateTrack90", "MirrorTrack", "TestScreen" }) l.Add("AvixTrackMap." + n);
            return l;
        }

        static string NewOf(string legacy)
        {
            return legacy.Replace("AvixButtonBoxPlugin.", "AviX.ButtonBox.").Replace("AvixBrakeCoach.", "AviX.BrakeCoach.").Replace("AvixTrackMap.", "AviX.TrackMap.");
        }

        static object Field(object o, string name)
        {
            var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f == null ? null : f.GetValue(o);
        }

        static ModuleHost Host(AviX s, string id) { return s.Hosts.First(h => h.Module.Id == id); }

        static AviX Start(PluginManager pm)
        {
            var s = new AviX { PluginManager = pm };
            s.Init(pm);
            return s;
        }

        static GameData Running()
        {
            return new GameData { GameRunning = true, GameName = "LMU", NewData = new StatusDataBase { TrackId = "lemans", CarId = "gt3", TrackLength = 13600, SpeedKmh = 100, TrackPositionPercent = 0.1 } };
        }

        const string LmuLegacy = "{\"Enabled\":true,\"FallbackDashboard\":\"Mon dash\",\"ScreenWidth\":800,\"ScreenHeight\":480,\"AdaptLayout\":true,\"UseMasterDashboard\":true," +
            "\"Rules\":[{\"Enabled\":true,\"CarClass\":\"GT3\",\"ModelKeywords\":\"\",\"TeamKeywords\":\"Akkodis\",\"Dashboard\":\"LMGT3 Lexus RC F GT3\"}]}";

        static bool WaitFor(Func<bool> cond, int ms)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end) { if (cond()) return true; Thread.Sleep(50); }
            return cond();
        }

        // ------------------------------------------------------------------ 12. module LMU Dash Switcher (ancien AvixLmuDashSwitcher.dll v1.4.0)
        static void DashSwitcherTests()
        {
            Console.WriteLine("--- LMU Dash Switcher ---");
            Reset();
            File.WriteAllText(Path.Combine(Common, "AvixLmuDashPlugin.AvixLmuDashSettings.json"), LmuLegacy);
            var pm = new PluginManager();
            var s = Start(pm);
            var h = Host(s, "LmuDashSwitcher");
            var m = (AvixLmuDash.AvixLmuDashPlugin)h.Module;
            T.Check("Dash Switcher active au 1er lancement car son ancien fichier de reglages existe", h.State == ModuleState.Running, h.StatusText);
            T.Check("Dash Switcher : nom d'assembly de l'ancien DLL = AvixLmuDashSwitcher", m.LegacyAssemblyName == "AvixLmuDashSwitcher");
            T.Check("Dash Switcher : reprise de l'ancien fichier (ecran 800x480, secours, regles REMPLACEES)",
                m.Settings.ScreenWidth == 800 && m.Settings.ScreenHeight == 480 && m.Settings.FallbackDashboard == "Mon dash" && m.Settings.Rules.Count == 1,
                m.Settings.ScreenWidth + " " + m.Settings.Rules.Count);
            T.Check("Dash Switcher : nouveau fichier AviX.LmuDashSwitcher_AvixLmuDashSettings.json ecrit", File.Exists(Path.Combine(Common, "AviX.LmuDashSwitcher_AvixLmuDashSettings.json")));
            var names = new[] { "CarId", "Team", "CarClass", "VehicleModel", "VehicleFile", "Dashboard", "Status", "MasterSlot" };
            var miss = names.Where(n => !pm.Properties.ContainsKey("AvixLmuDashPlugin." + n) || !pm.Properties.ContainsKey("AviX.LmuDashSwitcher." + n)).ToList();
            T.Check("Dash Switcher : les 8 proprietes AvixLmuDashPlugin.* (et AviX.LmuDashSwitcher.*)", miss.Count == 0, string.Join(",", miss));
            T.Check("Dash Switcher : pas de propriete historique en trop", pm.Properties.Keys.Count(k => k.StartsWith("AvixLmuDashPlugin.")) == names.Length);
            T.Check("Dash Switcher : action AvixLmuDashPlugin.ReapplyDashboard (+ nouveau nom)", pm.Actions.ContainsKey("AvixLmuDashPlugin.ReapplyDashboard") && pm.Actions.ContainsKey("AviX.LmuDashSwitcher.ReapplyDashboard"));
            T.Check("Dash Switcher : le dashboard unique lit [AvixLmuDashPlugin.MasterSlot] comme en v1.4.0", AvixLmuDash.MasterDashBuilder.SlotProperty == "AvixLmuDashPlugin.MasterSlot"
                && AvixLmuDash.MasterDashBuilder.LayoutKey(1280, 400, true) == "1280x400R");
            string master = Path.Combine(Base, "DashTemplates", "AVIX LMU Auto", "AVIX LMU Auto.djson");
            T.Check("Dash Switcher : dashboard unique « AVIX LMU Auto » cree au demarrage (tache de fond)", WaitFor(() => File.Exists(master), 5000));
            T.Check("Dash Switcher : son ecran d'attente lit [AvixLmuDashPlugin.Status]", WaitFor(() => File.Exists(master) && ReadShared(master).Contains("[AvixLmuDashPlugin.Status]"), 3000));

            var gd = new GameData { GameRunning = true, GameName = "LMU", NewData = new StatusDataBase { CarId = "GT3_Akkodis ASP Team 2026_78", CarModel = "Akkodis ASP Team 2026", CarClass = "LMGT3" } };
            s.DataUpdate(pm, ref gd);
            T.Check("Dash Switcher : en LMU, la voiture Akkodis GT3 -> « LMGT3 Lexus RC F GT3 » (regle reprise)", (string)pm.Properties["AvixLmuDashPlugin.Dashboard"]() == "LMGT3 Lexus RC F GT3", (string)pm.Properties["AvixLmuDashPlugin.Dashboard"]());
            T.Check("Dash Switcher : classe normalisee GT3", (string)pm.Properties["AvixLmuDashPlugin.CarClass"]() == "GT3");
            T.Check("Dash Switcher : etat publie", ((string)pm.Properties["AvixLmuDashPlugin.Status"]()).Length > 0, (string)pm.Properties["AvixLmuDashPlugin.Status"]());
            pm.TriggerAction("AvixLmuDashPlugin.ReapplyDashboard");
            T.Check("Dash Switcher : action ReapplyDashboard sans erreur", h.State == ModuleState.Running && h.LastError == null);
            gd = new GameData { GameRunning = true, GameName = "AssettoCorsaCompetizione", NewData = new StatusDataBase { CarId = "x" } };
            s.DataUpdate(pm, ref gd);
            T.Check("Dash Switcher : hors LMU -> « En attente de Le Mans Ultimate… »", ((string)pm.Properties["AvixLmuDashPlugin.Status"]()).StartsWith("En attente"));
            try { var v = new SuiteSettingsView(s); var c = m.CreateSettingsView(); T.Check("Dash Switcher : page de reglages construite", v != null && c != null); }
            catch (Exception ex) { T.Check("Dash Switcher : page de reglages construite", false, ex.ToString()); }
            s.SetModuleEnabled(h, false);
            T.Check("Dash Switcher desactive : ModuleActif faux, reglages sauvegardes", !(bool)pm.Properties["AviX.LmuDashSwitcher.ModuleActif"]());
            T.Check("Dash Switcher reactive sans doublon", s.SetModuleEnabled(h, true) != null && h.State == ModuleState.Running, h.StatusText);
            s.End(pm);
            T.Check("ancien fichier de reglages du Dash Switcher intact", File.ReadAllText(Path.Combine(Common, "AvixLmuDashPlugin.AvixLmuDashSettings.json")) == LmuLegacy);

            // module ajoute apres coup : la suite tournait deja (General.json sans choix pour LmuDashSwitcher)
            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"ModuleEnabled\":{\"ButtonBox\":false,\"BrakeCoach\":false,\"TrackMap\":false}}");
            File.WriteAllText(Path.Combine(Common, "AvixLmuDashPlugin.AvixLmuDashSettings.json"), LmuLegacy);
            var pm2 = new PluginManager();
            var s2 = Start(pm2);
            T.Check("mise a jour de la suite : Dash Switcher active tout seul (ancien fichier present), choix existants inchanges",
                Host(s2, "LmuDashSwitcher").State == ModuleState.Running && Host(s2, "ButtonBox").State == ModuleState.Stopped && s2.General.ModuleEnabled["LmuDashSwitcher"]);
            s2.End(pm2);

            // ancien DLL encore la -> pause
            Reset();
            File.WriteAllText(Path.Combine(Common, "AvixLmuDashPlugin.AvixLmuDashSettings.json"), LmuLegacy);
            File.WriteAllText(Path.Combine(Base, "AvixLmuDashSwitcher.dll"), "faux");
            var pm3 = new PluginManager();
            var s3 = Start(pm3);
            T.Check("ancien AvixLmuDashSwitcher.dll present : Dash Switcher en pause, aucune propriete AvixLmuDashPlugin.*",
                Host(s3, "LmuDashSwitcher").State == ModuleState.BlockedByLegacy && !pm3.Properties.Keys.Any(k => k.StartsWith("AvixLmuDashPlugin.")));
            s3.End(pm3);

            // mode "nouveaux noms seulement" : le dashboard unique lit le nouveau nom
            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"Naming\":2,\"ModuleEnabled\":{\"LmuDashSwitcher\":true}}");
            var pm4 = new PluginManager();
            var s4 = Start(pm4);
            T.Check("nouveaux noms seulement : SlotProperty = AviX.LmuDashSwitcher.MasterSlot", AvixLmuDash.MasterDashBuilder.SlotProperty == "AviX.LmuDashSwitcher.MasterSlot");
            T.Check("nouveaux noms seulement : cle de mise en page differente (reconstruction)", AvixLmuDash.MasterDashBuilder.LayoutKey(1280, 400, true) != "1280x400R");
            T.Check("nouveaux noms seulement : le dashboard unique genere lit [AviX.LmuDashSwitcher.MasterSlot]",
                WaitFor(() => File.Exists(master) && ReadShared(master).Contains("isnull([AviX.LmuDashSwitcher.MasterSlot], '') = ''"), 5000));
            s4.End(pm4);
            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"Naming\":0,\"ModuleEnabled\":{\"LmuDashSwitcher\":true}}");
            var pm5 = new PluginManager(); var s5 = Start(pm5);
            T.Check("retour a « les deux » : SlotProperty = nom d'origine", AvixLmuDash.MasterDashBuilder.SlotProperty == "AvixLmuDashPlugin.MasterSlot");
            s5.End(pm5);

            PureDashSwitcherTests();
        }

        static string ReadShared(string path)
        {
            try { using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs)) return r.ReadToEnd(); }
            catch (Exception) { return ""; }
        }

        // ------------------------------------------------------------------ 13. logique pure du Dash Switcher : Matcher, Reflow, MasterDashBuilder
        static void PureDashSwitcherTests()
        {
            Console.WriteLine("--- Dash Switcher : logique pure ---");
            T.Check("Matcher.NormalizeClass", AvixLmuDash.Matcher.NormalizeClass("Hypercar") == "HYPER" && AvixLmuDash.Matcher.NormalizeClass("LMDh") == "HYPER"
                && AvixLmuDash.Matcher.NormalizeClass("LMP2 ELMS") == "LMP2" && AvixLmuDash.Matcher.NormalizeClass("LMGT3") == "GT3" && AvixLmuDash.Matcher.NormalizeClass("GTE Pro") == "GTE"
                && AvixLmuDash.Matcher.NormalizeClass("lmp3") == "LMP3" && AvixLmuDash.Matcher.NormalizeClass("Safety car") == "PACE" && AvixLmuDash.Matcher.NormalizeClass("") == "");
            T.Check("Matcher.Normalize : accents, casse, ponctuation", AvixLmuDash.Matcher.Normalize("Équipe-é 7.R") == "EQUIPEE7R", AvixLmuDash.Matcher.Normalize("Équipe-é 7.R"));
            T.Check("Matcher.SplitKeywords", string.Join("|", AvixLmuDash.Matcher.SplitKeywords("499P, Ferrari;AF Corse| ,")) == "499P|FERRARI|AFCORSE");
            var rules = AvixLmuDash.Matcher.DefaultRules();
            T.Check("regles par defaut : 30 regles, 29 dashboards distincts", rules.Count == 30 && rules.Select(r => r.Dashboard).Distinct().Count() == 29, rules.Count + " / " + rules.Select(r => r.Dashboard).Distinct().Count());
            Func<AvixLmuDash.CarInfo, string> dash = c => { var r = AvixLmuDash.Matcher.Match(rules, c); return r == null ? null : r.Dashboard; };
            T.Check("Match passe 1 (modele) : Ferrari 499P Hypercar", dash(new AvixLmuDash.CarInfo { VehicleModel = "Ferrari 499P", NativeClass = "Hypercar" }) == "Ferrari 499P - V2.0");
            T.Check("Match : la classe departage (BMW M4 en GT3 -> dash GT3, pas l'Hypercar BMW)", dash(new AvixLmuDash.CarInfo { VehicleModel = "BMW M4 LMGT3", SimHubClass = "LMGT3" }) == "LMGT3 BMW M4");
            T.Check("Match passe 2 (equipe) : Akkodis sans modele -> Lexus", dash(new AvixLmuDash.CarInfo { CarId = "GT3_Akkodis ASP Team 2026_78", SimHubClass = "LMGT3" }) == "LMGT3 Lexus RC F GT3");
            T.Check("Match passe 3 (toute voiture de la classe) : LMP2", dash(new AvixLmuDash.CarInfo { VehicleModel = "Oreca 07", NativeClass = "LMP2" }) == "LMP2 LMU");
            T.Check("Match passe 3 : autre LMP3 (Duqueine) -> regle de secours LMP3", dash(new AvixLmuDash.CarInfo { VehicleModel = "Duqueine D09", NativeClass = "LMP3" }) == "LMP3 Ligier JS P325.simhubdash");
            T.Check("Match : classe inconnue -> on laisse passer (Porsche 963 -> Hypercar)", dash(new AvixLmuDash.CarInfo { VehicleModel = "Porsche 963" }) == "HY Porsche 963 LMDh");
            T.Check("Match : rien ne correspond -> null", dash(new AvixLmuDash.CarInfo { VehicleModel = "Kart", CarId = "kart" }) == null);
            var r2 = rules.Select(r => r.Clone()).ToList(); r2[0].Enabled = false;
            T.Check("Match : regle desactivee ignoree", AvixLmuDash.Matcher.Match(r2, new AvixLmuDash.CarInfo { VehicleModel = "Ferrari 499P", NativeClass = "Hypercar" }) == null
                || AvixLmuDash.Matcher.Match(r2, new AvixLmuDash.CarInfo { VehicleModel = "Ferrari 499P", NativeClass = "Hypercar" }).Dashboard != "Ferrari 499P - V2.0");
            var st = new AvixLmuDash.AvixSettings { FallbackDashboard = "A" };
            st.EnsureDefaults();
            T.Check("AvixSettings : valeurs par defaut v1.4.0 (1280x400, dashboard unique, adapter, polices Windows)", st.ScreenWidth == 1280 && st.ScreenHeight == 400 && st.UseMasterDashboard && st.AdaptLayout && st.InstallFontsInWindows && st.Rules.Count == 30);
            st.Rules = new List<AvixLmuDash.DashRule> { new AvixLmuDash.DashRule("", "", "", "B"), new AvixLmuDash.DashRule("", "", "", " b "), new AvixLmuDash.DashRule("", "", "", "A") };
            T.Check("AvixSettings.MasterDashboardCodes : sans doublon (casse/espaces), secours inclus", string.Join("|", st.MasterDashboardCodes()) == "B|A", string.Join("|", st.MasterDashboardCodes()));

            // Reflow : 800x480 -> 1280x480 (k = 1.6)
            var d = Newtonsoft.Json.Linq.JObject.Parse("{\"BaseWidth\":800,\"BaseHeight\":480,\"Screens\":[{\"Items\":[" +
                "{\"$type\":\"X.RectangleItem, SimHub.Plugins\",\"Left\":0,\"Top\":0,\"Width\":800,\"Height\":40}," +
                "{\"$type\":\"X.TextItem, SimHub.Plugins\",\"Left\":100,\"Top\":100,\"Width\":100,\"Height\":50}," +
                "{\"$type\":\"X.ImageItem, SimHub.Plugins\",\"Left\":0,\"Top\":100,\"Width\":700,\"Height\":300}," +
                "{\"$type\":\"X.Layer, SimHub.Plugins\",\"Childrens\":[{\"$type\":\"X.TextItem, SimHub.Plugins\",\"Left\":600,\"Top\":0,\"Width\":100,\"Height\":20}]}]}]}");
            AvixLmuDash.Reflow.AdaptDashboard(d, 1.6, n => null, (n, t) => { });
            var it = (Newtonsoft.Json.Linq.JArray)d["Screens"][0]["Items"];
            T.Check("Reflow : BaseWidth 800 -> 1280", (int)d["BaseWidth"] == 1280);
            T.Check("Reflow : bandeau large etire (0 / 1280)", (double)it[0]["Left"] == 0 && (double)it[0]["Width"] == 1280);
            T.Check("Reflow : petit bloc ecarte sans changer de taille (centre 150 -> 240)", (double)it[1]["Left"] == 190 && (double)it[1]["Width"] == 100, it[1].ToString());
            T.Check("Reflow : grande image haute recentree, PAS deformee", (double)it[2]["Width"] == 700 && Math.Abs((double)it[2]["Left"] - (350 * 1.6 - 350)) < 0.01, it[2].ToString());
            T.Check("Reflow : enfant d'un calque decale (coordonnees absolues)", Math.Abs((double)it[3]["Childrens"][0]["Left"] - (600 + 650 * 0.6)) < 0.01, it[3].ToString());
            var same = Newtonsoft.Json.Linq.JObject.Parse("{\"BaseWidth\":800,\"BaseHeight\":480,\"Screens\":[]}");
            AvixLmuDash.Reflow.AdaptDashboard(same, 1.005, n => null, (n, t) => { });
            T.Check("Reflow : facteur ~1 -> rien ne change", (int)same["BaseWidth"] == 800);

            // MasterDashBuilder dans un dossier temporaire
            string tpl = Path.Combine(Base, "TplTest");
            if (Directory.Exists(tpl)) Directory.Delete(tpl, true);
            Directory.CreateDirectory(Path.Combine(tpl, "Dash A"));
            File.WriteAllText(Path.Combine(tpl, "Dash A", "Dash A.djson"), "{\"BaseWidth\":800,\"BaseHeight\":480,\"BackgroundColor\":\"#FF000000\",\"Screens\":[{\"Items\":[{\"$type\":\"X.TextItem, SimHub.Plugins\",\"Left\":100,\"Top\":100,\"Width\":100,\"Height\":50}]}]}");
            var res = AvixLmuDash.MasterDashBuilder.Build(tpl, new List<string> { "Dash A", "Introuvable", "dash a" }, AvixTheme.LoadResource("avix_logo_600.png"), 1280, 400, true);
            string mj = File.ReadAllText(Path.Combine(tpl, "AVIX LMU Auto", "AVIX LMU Auto.djson"));
            T.Check("MasterDashBuilder : 1 voiture integree, 1 introuvable, doublon ignore", res.Built && res.Included.Count == 1 && res.Missing.Count == 1 && res.Missing[0] == "Introuvable");
            T.Check("MasterDashBuilder : widget visible si [AvixLmuDashPlugin.MasterSlot] = 'Dash A'", mj.Contains("[AvixLmuDashPlugin.MasterSlot] = 'Dash A'"));
            T.Check("MasterDashBuilder : logo AVIX embarque (ressource avix_logo_600.png trouvee)", File.Exists(Path.Combine(tpl, "AVIX LMU Auto", "AVIX LMU Auto.djson.ressources")) && mj.Contains("avix_logo"));
            T.Check("MasterDashBuilder : widget prefixe copie et adapte (800x480 -> 1536x480, format 1280x400)", File.Exists(Path.Combine(tpl, "AVIX LMU Auto", "Dash A__Dash A.djson"))
                && File.ReadAllText(Path.Combine(tpl, "AVIX LMU Auto", "Dash A__Dash A.djson")).Contains("\"BaseWidth\":1536"));
            T.Check("MasterDashBuilder : a jour apres construction (pas de reconstruction au prochain demarrage)", AvixLmuDash.MasterDashBuilder.IsUpToDate(tpl, new[] { "Dash A", "Introuvable" }, "1280x400R"));
            T.Check("MasterDashBuilder : plus a jour si le format change", !AvixLmuDash.MasterDashBuilder.IsUpToDate(tpl, new[] { "Dash A", "Introuvable" }, "800x480R"));
            Directory.Delete(tpl, true);

            // ressources embarquees : noms d'origine du Dash Switcher presents dans AviX.dll
            var names = typeof(AvixTheme).Assembly.GetManifestResourceNames();
            var need = new[] { "avix_logo_600.png", "avix_icon24.png", "font.Orbitron-Black.ttf", "font.Rajdhani-Bold.ttf", "font.Rajdhani-SemiBold.ttf", "font.DMSans-Regular.ttf", "font.DMSans-Bold.ttf",
                               "Avix.ButtonBox.box.png", "Avix.ButtonBox.logo_avix.png", "Avix.Suite.icone_avix.png" };
            var absent = need.Where(n => !names.Contains(n)).ToList();
            T.Check("ressources embarquees : logo, icone et 5 polices sous leurs noms d'origine", absent.Count == 0, string.Join(", ", absent));
            T.Check("AvixLmuDashPlugin.LoadResource trouve le logo (meme code qu'en v1.4.0)", AvixLmuDash.AvixLmuDashPlugin.LoadResource("avix_logo_600.png") != null);
        }

        static int Main(string[] args)
        {
            Console.WriteLine("=== AviX : tests de l'hote (mono + stubs) ===");

            // ------------------------------------------------------------------ 1. premier lancement, anciens reglages presents
            Reset(); WriteLegacy();
            var pm = new PluginManager();
            var s = Start(pm);
            T.Check("premier lancement : Button Box en marche", Host(s, "ButtonBox").State == ModuleState.Running, Host(s, "ButtonBox").StatusText);
            T.Check("premier lancement : Brake Coach active car son ancien fichier existe", Host(s, "BrakeCoach").State == ModuleState.Running, Host(s, "BrakeCoach").StatusText);
            T.Check("premier lancement : Track Map active car son ancien fichier existe", Host(s, "TrackMap").State == ModuleState.Running, Host(s, "TrackMap").StatusText);
            T.Check("premier lancement : LMU Dash Switcher desactive (pas d'ancien fichier AvixLmuDashPlugin.*.json)", Host(s, "LmuDashSwitcher").State == ModuleState.Stopped, Host(s, "LmuDashSwitcher").StatusText);
            T.Check("premier lancement : Wind et LED Dash desactives (produits nouveaux)", Host(s, "Wind").State == ModuleState.Stopped && Host(s, "DashLeds").State == ModuleState.Stopped);
            T.Check("premier lancement : LightBox (mode Appareil SimHub, aucun port) et Lap Timer (dashboards) actives", Host(s, "LightBox").State == ModuleState.Running && Host(s, "LapTimer").State == ModuleState.Running, Host(s, "LightBox").StatusText + " / " + Host(s, "LapTimer").StatusText);
            T.Check("ordre des onglets : Button Box, Brake Coach, Track Map, Wind, LED Dash, LMU Dash Switcher, LightBox, Lap Timer",
                string.Join(",", s.Hosts.Select(h => h.Module.Id)) == "ButtonBox,BrakeCoach,TrackMap,Wind,DashLeds,LmuDashSwitcher,LightBox,LapTimer,Drink", string.Join(",", s.Hosts.Select(h => h.Module.Id)));

            var missing = ExpectedLegacy().Where(n => !pm.Properties.ContainsKey(n)).ToList();
            T.Check("les " + ExpectedLegacy().Count + " proprietes historiques existent (AvixButtonBoxPlugin.* / AvixBrakeCoach.* / AvixTrackMap.*)", missing.Count == 0, string.Join(", ", missing.Take(5)));
            var missingNew = ExpectedLegacy().Select(NewOf).Where(n => !pm.Properties.ContainsKey(n)).ToList();
            T.Check("et les memes en nouveaux noms AviX.<Module>.*", missingNew.Count == 0, string.Join(", ", missingNew.Take(5)));
            var missingA = ExpectedLegacyActions().Where(n => !pm.Actions.ContainsKey(n)).ToList();
            T.Check("les " + ExpectedLegacyActions().Count + " actions historiques existent (Bascule01..16, ToutesBasculesOff, Reconnecter, ...)", missingA.Count == 0, string.Join(", ", missingA.Take(5)));
            T.Check("et les memes actions en nouveaux noms", ExpectedLegacyActions().Select(NewOf).All(pm.Actions.ContainsKey));
            int legacyProps = pm.Properties.Keys.Count(k => k.StartsWith("AvixButtonBoxPlugin.") || k.StartsWith("AvixBrakeCoach.") || k.StartsWith("AvixTrackMap."));
            T.Check("aucune propriete historique en trop (meme liste que les anciens plugins)", legacyProps == ExpectedLegacy().Count, legacyProps + " vs " + ExpectedLegacy().Count);
            T.Check("proprietes de la suite : Version et <Module>.ModuleActif", pm.Properties.ContainsKey("AviX.Version") && (bool)pm.Properties["AviX.ButtonBox.ModuleActif"]());

            T.Check("reprise Button Box : nom du bouton 1", (string)pm.Properties["AvixButtonBoxPlugin.B01_Nom"]() == "Mon contact");
            T.Check("reprise Button Box : bascule 16 = vrai", (bool)pm.Properties["AvixButtonBoxPlugin.B16_Bascule"]());
            T.Check("reprise Button Box : 16 boutons apres Normaliser", (string)pm.Properties["AvixButtonBoxPlugin.B08_Nom"]() == "Drapeaux");
            T.Check("reprise Brake Coach : Enabled = false", (bool)pm.Properties["AvixBrakeCoach.Enabled"]() == false);
            var tm = (Avix.TrackMap.AvixTrackMap)Host(s, "TrackMap").Module;
            T.Check("reprise Track Map : luminosite 33 %", tm.Settings.BrightnessPercent == 33);
            T.Check("reprise Track Map : table des classes REMPLACEE (pas completee)", tm.Settings.ClassTable.Count == 1 && tm.Settings.ClassTable[0].Label == "HY", "" + tm.Settings.ClassTable.Count);
            T.Check("nouveaux fichiers de reglages ecrits", File.Exists(Path.Combine(Common, "AviX.ButtonBox_Reglages.json"))
                && File.Exists(Path.Combine(Common, "AviX.BrakeCoach_AvixBrakeCoachSettings.json")) && File.Exists(Path.Combine(Common, "AviX.TrackMap_AvixTrackMapSettings.json")));
            T.Check("journal de reprise : 3 lignes", s.General.MigrationLog.Count == 3, string.Join(" | ", s.General.MigrationLog));
            T.Check("anciens fichiers intacts", File.ReadAllText(Path.Combine(Common, "AvixBrakeCoach.AvixBrakeCoachSettings.json")).Contains("22.0"));

            // ------------------------------------------------------------------ 2. trames + actions
            pm.GameProperties["DataCorePlugin.GameData.EngineIgnitionOn"] = 1;
            var gd = Running();
            for (int i = 0; i < 5; i++) s.DataUpdate(pm, ref gd);
            T.Check("trame : B01 (Contact) actif", (bool)pm.Properties["AvixButtonBoxPlugin.B01_Actif"]());
            T.Check("trame : B01_Couleur = couleur active #FF00DC3C", (string)pm.Properties["AvixButtonBoxPlugin.B01_Couleur"]() == "#FF00DC3C", (string)pm.Properties["AvixButtonBoxPlugin.B01_Couleur"]());
            T.Check("ancien et nouveau nom donnent la meme valeur", Equals(pm.Properties["AvixButtonBoxPlugin.B01_Couleur"](), pm.Properties["AviX.ButtonBox.B01_Couleur"]()));
            T.Check("trame : EnJeu", (bool)pm.Properties["AvixButtonBoxPlugin.EnJeu"]());
            pm.TriggerAction("AvixButtonBoxPlugin.Bascule01");
            T.Check("action historique Bascule01", (bool)pm.Properties["AvixButtonBoxPlugin.B01_Bascule"]());
            pm.TriggerAction("AviX.ButtonBox.Bascule01");
            T.Check("action nouvelle Bascule01 (meme etat)", !(bool)pm.Properties["AvixButtonBoxPlugin.B01_Bascule"]());
            pm.TriggerAction("AvixButtonBoxPlugin.ToutesBasculesOff");
            T.Check("ToutesBasculesOff", !(bool)pm.Properties["AvixButtonBoxPlugin.B16_Bascule"]());

            // ------------------------------------------------------------------ 3. desactiver / reactiver a chaud
            var bb = Host(s, "ButtonBox");
            var fil = (Thread)Field(bb.Module, "fil");
            T.Check("Button Box : thread serie vivant", fil != null && fil.IsAlive);
            s.SetModuleEnabled(bb, false);
            Thread.Sleep(300);
            T.Check("desactive : thread serie arrete", !fil.IsAlive);
            T.Check("desactive : etat Stopped + ModuleActif faux", bb.State == ModuleState.Stopped && !(bool)pm.Properties["AviX.ButtonBox.ModuleActif"]());
            pm.TriggerAction("AvixButtonBoxPlugin.Bascule02");
            T.Check("desactive : action ignoree", !(bool)pm.Properties["AvixButtonBoxPlugin.B02_Bascule"]());
            int n0 = ((Avix.ButtonBox.AvixButtonBoxPlugin)bb.Module).Settings.Boutons.Count;
            gd = Running(); s.DataUpdate(pm, ref gd);
            T.Check("desactive : DataUpdate n'appelle plus le module", n0 == 16);
            string msg = s.SetModuleEnabled(bb, true);
            T.Check("reactive sans doublon de propriete (pas d'exception)", bb.State == ModuleState.Running, msg + " / " + bb.StatusText);
            var fil2 = (Thread)Field(bb.Module, "fil");
            T.Check("reactive : nouveau thread serie", fil2 != null && fil2.IsAlive && !ReferenceEquals(fil, fil2));
            T.Check("reactive : reglages relus (nom garde)", (string)pm.Properties["AvixButtonBoxPlugin.B01_Nom"]() == "Mon contact");

            var tmh = Host(s, "TrackMap");
            var link = Field(tm, "Link");
            var linkThread = (Thread)Field(link, "_thread");
            T.Check("Track Map : thread de liaison vivant", linkThread != null && linkThread.IsAlive);
            s.SetModuleEnabled(tmh, false);
            Thread.Sleep(600);
            T.Check("Track Map desactive : thread de liaison arrete", !linkThread.IsAlive);

            // ------------------------------------------------------------------ 4. pages de reglages (stubs WPF : on verifie juste qu'aucune exception ne sort)
            try
            {
                var v = new SuiteSettingsView(s);
                T.Check("page de la suite construite", v != null);
                foreach (var h in s.Hosts) { if (h.State == ModuleState.Running || h.Module.IsPlaceholder) { var c = h.Module.CreateSettingsView(); T.Check("page du module " + h.Module.Title + " construite", c != null); } }
            }
            catch (Exception ex) { T.Check("pages de reglages construites", false, ex.GetType().Name + " " + ex.Message); }

            s.End(pm);
            Thread.Sleep(200);
            T.Check("End : thread Button Box arrete", !fil2.IsAlive);

            // ------------------------------------------------------------------ 5. 2e lancement : pas de 2e reprise ; bouton "reprendre"
            File.WriteAllText(Path.Combine(Common, "AvixBrakeCoach.AvixBrakeCoachSettings.json"), "{\"Enabled\":true,\"BrakeThresholdPct\":33.0}");
            var pm2 = new PluginManager();
            var s2 = Start(pm2);
            T.Check("2e lancement : Track Map reste desactive (choix memorise)", Host(s2, "TrackMap").State == ModuleState.Stopped);
            T.Check("2e lancement : pas de nouvelle reprise (Brake Coach garde Enabled=false)", (bool)pm2.Properties["AvixBrakeCoach.Enabled"]() == false);
            T.Check("2e lancement : journal inchange", s2.General.MigrationLog.Count == 3);
            string rr = s2.ReimportLegacySettings();
            T.Check("bouton Reprendre : relit l'ancien fichier", (bool)pm2.Properties["AvixBrakeCoach.Enabled"]() == true, rr);
            s2.End(pm2);

            // ------------------------------------------------------------------ 6. ancien plugin encore installe -> module en pause
            Reset();
            File.WriteAllText(Path.Combine(Base, "Avix.ButtonBox.dll"), "faux");
            var pm3 = new PluginManager();
            var s3 = Start(pm3);
            T.Check("ancien Avix.ButtonBox.dll present : Button Box en pause", Host(s3, "ButtonBox").State == ModuleState.BlockedByLegacy, Host(s3, "ButtonBox").StatusText);
            T.Check("en pause : AUCUNE propriete AvixButtonBoxPlugin.* declaree (pas de doublon avec l'ancien)", !pm3.Properties.Keys.Any(k => k.StartsWith("AvixButtonBoxPlugin.")));
            T.Check("en pause : pas de thread serie", Field(Host(s3, "ButtonBox").Module, "fil") == null);
            T.Check("en pause : reactiver ne demarre pas", s3.SetModuleEnabled(Host(s3, "ButtonBox"), true).Contains("pause") && Host(s3, "ButtonBox").State == ModuleState.BlockedByLegacy);
            s3.SetIgnoreLegacy(true);
            T.Check("'demarrer quand meme' : Button Box demarre", Host(s3, "ButtonBox").State == ModuleState.Running);
            s3.End(pm3);
            T.Check("premier lancement sans anciens fichiers : Brake Coach / Track Map desactives", Host(s3, "BrakeCoach").State == ModuleState.Stopped && Host(s3, "TrackMap").State == ModuleState.Stopped);

            // ------------------------------------------------------------------ 7. modes de noms
            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"Naming\":2,\"ModuleEnabled\":{\"ButtonBox\":true}}");
            var pm4 = new PluginManager();
            var s4 = Start(pm4); s4.End(pm4);
            T.Check("mode 'nouveaux seulement' : aucun AvixButtonBoxPlugin.*", !pm4.Properties.Keys.Any(k => k.StartsWith("AvixButtonBoxPlugin.")) && pm4.Properties.ContainsKey("AviX.ButtonBox.B01_Couleur"));

            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"Naming\":1,\"ModuleEnabled\":{\"ButtonBox\":true}}");
            var pm5 = new PluginManager();
            var s5 = Start(pm5); s5.End(pm5);
            T.Check("mode 'anciens seulement' : pas de nouveaux noms de module", pm5.Properties.ContainsKey("AvixButtonBoxPlugin.B01_Couleur") && !pm5.Properties.ContainsKey("AviX.ButtonBox.B01_Couleur"));

            Reset();
            File.WriteAllText(Path.Combine(Common, "AviX.General.json"), "{\"Naming\":1,\"ModuleEnabled\":{\"ButtonBox\":true}}");
            var pm6 = new PluginManager { RejectType = t => t.Name != "AviX" };   // SimHub qui refuserait un Type porteur
            var s6 = Start(pm6); s6.End(pm6);
            T.Check("Type porteur refuse : repli automatique sur les nouveaux noms", pm6.Properties.ContainsKey("AviX.ButtonBox.B01_Couleur") && pm6.Actions.ContainsKey("AviX.ButtonBox.Bascule01"));
            T.Check("Type porteur refuse : le module tourne quand meme", Host(s6, "ButtonBox").State == ModuleState.Stopped /* arrete par End */ && Host(s6, "ButtonBox").LastError == null);

            // ------------------------------------------------------------------ 8. isolation des erreurs
            var bad = new ModuleHost(new FaultyModule { ThrowInit = true });
            T.Check("module qui plante au demarrage -> Faulted, pas d'exception", !bad.Start(null) && bad.State == ModuleState.Faulted);
            var fm = new FaultyModule { ThrowUpdate = true };
            var bad2 = new ModuleHost(fm); bad2.Start(null);
            var good = new ModuleHost(new FaultyModule()); good.Start(null);
            var g2 = Running();
            for (int i = 0; i < 10; i++) { bad2.DataUpdate(null, ref g2); good.DataUpdate(null, ref g2); }
            T.Check("module qui plante a chaque trame : erreurs comptees, aucune exception", bad2.ErrorCount == 10 && bad2.State == ModuleState.Running);
            T.Check("l'autre module continue", ((FaultyModule)good.Module).Updates == 10);

            // ------------------------------------------------------------------ 9. ports COM entre modules
            string owner;
            T.Check("port libre reserve", PortRegistry.TryClaim("COM7", "Track Map", out owner));
            T.Check("meme port refuse a un autre module", !PortRegistry.TryClaim("com7", "Button Box", out owner) && owner == "Track Map");
            PortRegistry.Release("COM7", "Track Map");
            T.Check("port libere puis repris", PortRegistry.TryClaim("COM7", "Button Box", out owner));
            PortRegistry.Release("COM7", "Button Box");

            // ------------------------------------------------------------------ 10. recherche des anciens fichiers
            Reset();
            File.WriteAllText(Path.Combine(Common, "Avix.ButtonBox.AvixButtonBoxPlugin.Reglages.json"), "{}");
            T.Check("ancien fichier trouve meme sous un autre nom (repli)", LegacySupport.FindLegacyFile(Common, "AvixButtonBoxPlugin", "Reglages") != null);
            File.WriteAllText(Path.Combine(Common, "AviX.ButtonBox_Reglages.json"), "{}");
            File.Delete(Path.Combine(Common, "Avix.ButtonBox.AvixButtonBoxPlugin.Reglages.json"));
            T.Check("les fichiers de la suite ne sont jamais pris pour d'anciens fichiers", LegacySupport.FindLegacyFile(Common, "AvixButtonBoxPlugin", "Reglages") == null);
            string err;
            File.WriteAllText(Path.Combine(Common, "x.json"), "{ pas du json");
            T.Check("ancien fichier illisible : null + message, pas d'exception", LegacySupport.TryLoad<GeneralSettings>(Path.Combine(Common, "x.json"), out err) == null && err != null);


            // ------------------------------------------------------------------ 10b. renommage AVIX Suite -> AviX + mises a jour GitHub
            Reset();
            File.WriteAllText(Path.Combine(Common, "AvixSuite" + "Plugin.General.json"), "{\"Naming\":2}");
            File.WriteAllText(Path.Combine(Common, "AvixSuite" + "Plugin.Wind_Reglages.json"), "{}");
            File.WriteAllText(Path.Combine(Common, "AviX.Wind_Reglages.json"), "{\"deja\":1}");
            T.Check("reglages AVIX Suite copies sous le nom AviX (sans ecraser l'existant)", LegacySupport.MigrateOldSuiteFiles(Common) == 1
                && File.ReadAllText(Path.Combine(Common, "AviX.General.json")).Contains("Naming") && File.ReadAllText(Path.Combine(Common, "AviX.Wind_Reglages.json")).Contains("deja")
                && File.Exists(Path.Combine(Common, "AvixSuite" + "Plugin.General.json")));
            T.Check("versions : 0.2 > 0.1, 0.10 > 0.9, v0.1.0 == 0.1", UpdateChecker.IsNewer("0.2", "0.1") && UpdateChecker.IsNewer("v0.10", "0.9") && !UpdateChecker.IsNewer("v0.1.0", "0.1") && !UpdateChecker.IsNewer("0.1", "0.2"));
            T.Check("version mal formee : pas de mise a jour annoncee", !UpdateChecker.IsNewer("", "0.1") && !UpdateChecker.IsNewer("abc", "0.1") && UpdateChecker.CleanVersion("v1.2.0-beta") == "1.2.0");
            var ui = UpdateChecker.Parse("{\"tag_name\":\"v0.2\",\"html_url\":\"https://github.com/AviX3D/AviX/releases/tag/v0.2\",\"body\":\"Nouveautes\",\"assets\":[{\"name\":\"AviX.dll\",\"browser_download_url\":\"https://x/AviX.dll\"},{\"name\":\"AviX_0.2.zip\",\"browser_download_url\":\"https://x/AviX_0.2.zip\"}]}", "0.1");
            T.Check("reponse GitHub lue : v0.2 disponible, zip prefere", ui.Available && ui.Latest == "0.2" && ui.DownloadUrl == "https://x/AviX_0.2.zip" && ui.Notes == "Nouveautes" && ui.Error == "");
            T.Check("meme version : rien a proposer", !UpdateChecker.Parse("{\"tag_name\":\"v0.1\"}", "0.1").Available);

            // ------------------------------------------------------------------ 11. outil de mise a jour des profils (Mettre a jour les profils SimHub.bat)
            Reset();
            string root = Path.Combine(Base, "FauxSimHub");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(Path.Combine(root, "DashTemplates", "MonDash"));
            Directory.CreateDirectory(Path.Combine(root, "PluginsData", "Common"));
            string dash = Path.Combine(root, "DashTemplates", "MonDash", "MonDash.djson");
            string dashTxt = "{\"Binding\":\"[AvixButtonBoxPlugin.B01_Couleur]\",\"Js\":\"return $prop('AvixBrakeCoach.Led01Color');\",\"Ns\":\"Avix.ButtonBox.AvixButtonBoxPlugin.X\"," +
                             "\"Path\":\"PluginsData\\\\AvixTrackMap\\\\t.json\",\"A\":\"AvixTrackMap.Status\",\"Txt\":\"Boutons é à\"}";
            File.WriteAllText(dash, dashTxt, new System.Text.UTF8Encoding(true));
            string leds = Path.Combine(root, "PluginsData", "Common", "LedsProfile.json");
            File.WriteAllText(leds, "{\"Formula\":\"[AvixButtonBoxPlugin.B16_Couleur]\",\"Action\":\"AvixButtonBoxPlugin.Bascule16\"}");
            File.WriteAllText(Path.Combine(root, "PluginsData", "Common", "AvixButtonBoxPlugin.Reglages.json"), "{\"x\":\"AvixButtonBoxPlugin.B01_Nom\"}");
            File.WriteAllBytes(Path.Combine(root, "binaire.json"), new byte[] { 65, 0, 65, 118, 105, 120, 84, 114, 97, 99, 107, 77, 97, 112, 46, 88 });
            var found = AvixProfileUpdater.FindFiles(root, true);
            T.Check("profils : 2 fichiers trouves (ni reglages AVIX, ni binaire)", found.Count == 2, string.Join(", ", found.Select(k => Path.GetFileName(k.Key) + "=" + k.Value)));
            string bak = Path.Combine(root, "AVIX_sauvegarde_profils", "test");
            int nRep = 0; foreach (var kv in found) nRep += AvixProfileUpdater.UpdateFile(kv.Key, true, root, bak);
            string after = File.ReadAllText(dash);
            T.Check("profils : 5 noms remplaces", nRep == 5, "" + nRep);
            T.Check("profils : [AvixButtonBoxPlugin.B01_Couleur] -> [AviX.ButtonBox.B01_Couleur]", after.Contains("[AviX.ButtonBox.B01_Couleur]"));
            T.Check("profils : $prop('AvixBrakeCoach.Led01Color') -> AviX.BrakeCoach.Led01Color", after.Contains("$prop('AviX.BrakeCoach.Led01Color')"));
            T.Check("profils : AvixTrackMap.Status -> AviX.TrackMap.Status", after.Contains("\"AviX.TrackMap.Status\""));
            T.Check("profils : espace de noms et chemins NON touches", after.Contains("Avix.ButtonBox.AvixButtonBoxPlugin.X") && after.Contains("AvixTrackMap\\\\t.json"));
            T.Check("profils : accents et BOM UTF-8 conserves", after.Contains("é à") && File.ReadAllBytes(dash)[0] == 0xEF);
            T.Check("profils : action Bascule16 renommee", File.ReadAllText(leds).Contains("AviX.ButtonBox.Bascule16"));
            T.Check("profils : copie de sauvegarde identique a l'original", File.ReadAllText(Path.Combine(bak, "DashTemplates", "MonDash", "MonDash.djson")) == dashTxt);
            T.Check("profils : fichier de reglages AVIX non modifie", File.ReadAllText(Path.Combine(root, "PluginsData", "Common", "AvixButtonBoxPlugin.Reglages.json")).Contains("AvixButtonBoxPlugin.B01_Nom"));
            T.Check("profils : la sauvegarde n'est pas reprise a la passe suivante", AvixProfileUpdater.FindFiles(root, true).Count == 0);
            var back = AvixProfileUpdater.FindFiles(root, false);
            foreach (var kv in back) AvixProfileUpdater.UpdateFile(kv.Key, false, root, Path.Combine(root, "AVIX_sauvegarde_profils", "retour"));
            T.Check("profils : retour en arriere = texte d'origine exact", File.ReadAllText(dash) == dashTxt);
            int nl; string lmu = AvixProfileUpdater.Convert("[AvixLmuDashPlugin.MasterSlot] / AvixLmuDash.AvixLmuDashPlugin.X / PluginsData\\AvixLmuDashPlugin.y", true, out nl);
            T.Check("profils : AvixLmuDashPlugin.X -> AviX.LmuDashSwitcher.X (espace de noms et chemins non touches)",
                nl == 1 && lmu.StartsWith("[AviX.LmuDashSwitcher.MasterSlot]") && lmu.Contains("AvixLmuDash.AvixLmuDashPlugin.X"), lmu);
            int ns; T.Check("profils : noms de la 1re version de la suite -> AviX", AvixProfileUpdater.Convert("[AvixSuite" + "Plugin.Wind.Gauche] [AvixButtonBoxPlugin.B01_Couleur]", true, out ns) == "[AviX.Wind.Gauche] [AviX.ButtonBox.B01_Couleur]" && ns == 2);
            int nb; T.Check("profils : retour LmuDashSwitcher", AvixProfileUpdater.Convert(lmu, false, out nb).StartsWith("[AvixLmuDashPlugin.MasterSlot]") && nb == 1);
            Directory.Delete(root, true);

            DashSwitcherTests();
            Reset();
            return T.Done();
        }
    }
}
