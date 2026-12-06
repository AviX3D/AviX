// Tests du coeur AVIX Drink (Modules/Drink/Core) : memes regles que l'appli Windows avix_drink.py v4.0.0.
using System;
using System.Collections.Generic;
using System.Linq;
using Avix.Drink.Core;
using Newtonsoft.Json.Linq;

static class DrinkTests
{
    static DrinkSettings S() { var s = new DrinkSettings(); s.Sanitize(); return s; }
    static DrinkController C(DrinkSettings s, string fw = "v2")
    {
        var c = new DrinkController(() => s, 0) { Clock = () => new DateTime(2026, 12, 2, 20, 0, 0) };
        if (fw != null) { c.OnConnected(fw, 0); c.Out.Clear(); }
        return c;
    }
    static string Drain(DrinkController c) { var r = string.Join("|", c.Out); c.Out.Clear(); return r; }

    public static void Run()
    {
        // ---- connexion
        var s = S();
        var c = new DrinkController(() => s, 0);
        c.OnConnected("v2", 0);
        T.Ok(Drain(c) == "0|SPD:255\n", "connexion V2 : pompe arretee puis debit envoye");
        c.OnConnected("v1", 0);
        T.Ok(Drain(c) == "0", "connexion V1 : pompe arretee, pas de SPD (ancien firmware)");
        var off = C(S(), null);
        off.OnInput(true, 1);
        T.Ok(off.Out.Count == 0 && off.Pump == PumpState.Off && off.Events.Any(e => e.Contains("Branche")), "box non connectee : rien n'est envoye");

        // ---- une dose par appui
        s = S(); s.DoseMs = 4000; c = C(s);
        c.OnInput(true, 1); T.Ok(Drain(c) == "1" && c.Pump == PumpState.On && c.Source == "app", "appui : pompe en marche");
        c.OnInput(true, 1.2); T.Ok(c.Out.Count == 0, "appui maintenu / repetition ignore");
        c.OnInput(false, 1.5); T.Ok(c.Pump == PumpState.On, "relache en mode dose : la dose continue");
        T.Near(c.Progress(3), 0.5, 1e-9, "progression a mi-dose");
        c.Tick(4.99); T.Ok(c.Pump == PumpState.On, "avant 4 s : toujours en marche");
        c.Tick(5.0); T.Ok(Drain(c) == "0" && c.Pump == PumpState.Off, "dose de 4 s : arret");
        T.Ok(c.SessionSips == 1 && Math.Abs(c.SessionS - 4) < 1e-9 && s.TodaySips == 1, "gorgee comptee (session + jour)");
        c.OnInput(true, 10); c.OnInput(false, 10.1); c.OnInput(true, 11);
        T.Ok(Drain(c) == "1|0" && c.Pump == PumpState.Off, "2e appui pendant la dose : arret");

        // ---- tant que j'appuie
        s = S(); s.Mode = DrinkMode.Hold; c = C(s);
        c.OnInput(true, 1); c.OnInput(false, 3);
        T.Ok(Drain(c) == "1|0" && c.SessionSips == 1 && Math.Abs(c.SessionS - 2) < 1e-9, "maintien : marche pendant l'appui, 2 s comptees");
        c.OnInput(true, 10); c.Tick(30.4); T.Ok(c.Pump == PumpState.On, "maintien : avant 20,5 s");
        c.Tick(30.6); T.Ok(c.Pump == PumpState.Off && Drain(c) == "1|0", "coupure de securite 20 s");
        T.Near(c.SessionS, 22, 1e-9, "duree comptee plafonnee a 20 s");
        c.OnInput(false, 31); T.Ok(c.Out.Count == 0, "relache apres la securite : rien");
        c.OnInput(true, 40); c.OnInputLost(41);
        T.Ok(c.Pump == PumpState.Off && Drain(c) == "1|0", "volant debranche en maintien : arret");

        // ---- bouton du capot (la box annonce)
        c = C(S());
        c.OnRx("PUMP:ON (serie)", 1); T.Ok(c.Pump == PumpState.Off, "echo de nos commandes ignore");
        c.OnRx("PUMP:ON (bouton)", 1); T.Ok(c.Pump == PumpState.On && c.Source == "capot" && c.Out.Count == 0, "bouton du capot : marche (sans commande)");
        c.OnInput(true, 1.5); T.Ok(c.Out.Count == 0, "declencheur pendant le capot : rien");
        c.OnInput(false, 1.6);
        c.OnRx("PUMP:OFF (bouton)", 3); T.Ok(c.Pump == PumpState.Off && c.SessionSips == 1 && Math.Abs(c.SessionS - 2) < 1e-9, "capot relache : arret, gorgee comptee");
        c.OnRx("PUMP:ON (bouton)", 4); c.OnRx("PUMP:OFF (securite 20s)", 24); T.Ok(c.Pump == PumpState.Off && c.Events.Any(e => e.Contains("sécurité")), "coupure securite de la box");
        c.OnRx("BTN:1", 30); c.OnRx("WARN: tension", 30); T.Ok(c.Events.Any(e => e.Contains("capot appuyé")) && c.Events.Any(e => e.Contains("WARN")), "BTN / WARN journalises");
        c.OnInput(true, 40); Drain(c);
        c.OnRx("=== AVIX DRINK SYSTEM V2 - pret ===", 41);
        T.Ok(c.Pump == PumpState.Off && Drain(c) == "SPD:255\n" && c.Events.Any(e => e.Contains("redémarré")), "redemarrage de la box : pompe consideree arretee, debit renvoye");

        // ---- debit
        c = C(S()); c.SetSpeed(10); T.Ok(s.Speed >= 0 && Drain(c) == "SPD:60\n", "debit borne a 60");
        var c1 = C(S(), "v1"); c1.SetSpeed(150); T.Ok(c1.Out.Count == 0, "V1 : pas de SPD");

        // ---- purge
        c = C(S());
        T.Ok(c.Purge(1) && Drain(c) == "2" && c.Pump == PumpState.Rev, "purge : a l'envers");
        c.OnInput(true, 2); T.Ok(c.Out.Count == 0, "declencheur ignore pendant la purge"); c.OnInput(false, 2.1);
        c.Tick(4.0); T.Ok(Drain(c) == "0" && c.Pump == PumpState.Off && !c.PurgeReady, "fin de purge apres 3 s, attente");
        T.Ok(!c.Purge(5) && c.Out.Count == 0, "purge refusee pendant 10 s");
        c.Tick(14.1); T.Ok(c.PurgeReady && c.Purge(14.2), "purge de nouveau possible");
        T.Ok(c.SessionSips == 0, "une purge n'est pas une gorgee");
        c = C(S()); c.TestDose(1); Drain(c); c.Purge(2);
        T.Ok(Drain(c) == "0|2", "purge pendant une dose : arret puis envers");

        // ---- amorcer
        c = C(S());
        c.Prime(true, 1); T.Ok(Drain(c) == "1" && c.Source == "prime", "amorcer : marche");
        c.Prime(false, 3); T.Ok(Drain(c) == "0" && c.SessionSips == 0, "amorcer relache : arret, pas compte");
        c.Prime(true, 10); c.Tick(30.1); T.Ok(c.Pump == PumpState.Off, "amorcer : 20 s max");

        // ---- calibration
        s = S(); c = C(s);
        c.CalibStart(1); T.Ok(Drain(c) == "1" && c.Source == "calib", "calibration : marche");
        c.Tick(11.0); T.Ok(c.Pump == PumpState.Off && c.CalibWaitingMl && c.SessionSips == 0, "calibration : 10 s puis attente des ml");
        T.Ok(!c.CalibSave(0) && !c.CalibSave(5000) && !c.CalibSave(double.NaN), "ml hors bornes refuses");
        T.Ok(c.CalibSave(250) && s.MlPerS == 25 && !c.CalibWaitingMl, "250 ml en 10 s = 25 ml/s");
        c.CalibStart(20); c.OnRx("PUMP:OFF (securite 20s)", 22);
        T.Ok(c.Events.Any(e => e.Contains("interrompue")), "calibration interrompue signalee");
        T.Ok(DrinkController.Qty(4, 2, 25) == "2 gorgées · 100 ml" && DrinkController.Qty(1.5, 1, 0) == "1 gorgée · 1.5 s de pompage", "quantites lisibles");

        // ---- pas de gorgee pour un appui trop court, bouton appris encore enfonce
        s = S(); s.Mode = DrinkMode.Hold; c = C(s);
        c.OnInput(true, 1); c.OnInput(false, 1.1); T.Ok(c.SessionSips == 0, "< 0,15 s : pas compte");
        s = S(); c = C(s);
        c.MarkHeld(); c.OnInput(true, 1); c.OnInput(false, 2); T.Ok(c.Out.Count == 0, "bouton appris encore enfonce : pas de dose");
        c.OnInput(true, 3); T.Ok(Drain(c) == "1", "appui suivant : dose");

        // ---- perte de liaison
        c = C(S()); c.TestDose(1); Drain(c); c.OnLost(2);
        T.Ok(!c.Connected && c.Pump == PumpState.Off && c.Out.Count == 0 && c.SessionSips == 1, "liaison perdue : pompe consideree arretee, file videe");

        // ---- rappel hydratation
        s = S(); s.ReminderMin = 1; c = C(s);
        T.Ok(!c.Tick(59), "rappel : pas avant 1 min");
        T.Ok(c.Tick(61) && c.Reminding(65) && !c.Reminding(72), "rappel apres 1 min sans gorgee, actif 10 s");
        T.Ok(!c.Tick(100), "pas de nouveau rappel tout de suite");
        c.TestDose(110); c.Tick(115);
        T.Ok(!c.Tick(170) && c.Tick(176), "une gorgee repousse le rappel");
        s.ReminderMin = 0; T.Ok(!c.Tick(1000), "rappel desactive");

        // ---- jour
        s = S(); s.Today = "2026-12-01"; s.TodayS = 50; s.TodaySips = 9; c = C(s);
        c.RollDay(0); T.Ok(s.Today == "2026-12-02" && s.TodaySips == 0 && s.TodayS == 0, "changement de jour : compteur du jour a zero");
        int saves = 0; c.Save = x => saves++; c.TestDose(1); c.Tick(6);
        T.Ok(s.TodaySips == 1 && saves >= 1, "gorgee : reglages enregistres");

        // ---- reprise des reglages de l'appli
        var v4 = JObject.Parse("{\"version\":4,\"binding\":{\"type\":\"gamepad\",\"guid\":\"0300abcd\",\"name\":\"Simucube 2 Pro \",\"button\":7},\"pump_mode\":\"hold\",\"dose_ms\":2500,\"speed\":200,\"last_port\":\"COM6\",\"forced_port\":null,\"ml_per_s\":12.5,\"reminder_min\":20,\"today\":\"2026-12-02\",\"today_s\":42.5,\"today_sips\":7}");
        var si = S(); var done = DrinkAppImport.Apply(v4, si);
        T.Ok(si.Mode == DrinkMode.Hold && si.DoseMs == 2500 && si.Speed == 200 && si.MlPerS == 12.5 && si.ReminderMin == 20 && si.LastPort == "COM6" && si.ForcedPort == "", "import v4 : reglages");
        T.Ok(si.Binding.Type == "gamepad" && si.Binding.Button == 7 && si.Binding.DeviceName == "Simucube 2 Pro" && si.Binding.Text.Contains("Bouton 8"), "import v4 : bouton du volant (numero affiche a partir de 1)");
        T.Ok(si.TodaySips == 7 && si.TodayS == 42.5 && done.Contains("calibration"), "import v4 : compteur du jour");
        var kb = JObject.Parse("{\"binding\":{\"type\":\"keyboard\",\"key\":\"f5\",\"scan\":63},\"pump_mode\":\"one_push\",\"dose_ms\":99999}");
        si = S(); DrinkAppImport.Apply(kb, si);
        T.Ok(si.Binding.Type == "keyboard" && si.Binding.Key == 0x74 && si.Binding.KeyName == "F5" && si.DoseMs == 15000 && si.Mode == DrinkMode.OnePush, "import : touche F5, dose bornee a 15 s");
        var v3 = JObject.Parse("{\"pump_mode\":\"push_to_drink\",\"assigned_btn\":3}");
        si = S(); DrinkAppImport.Apply(v3, si);
        T.Ok(si.Mode == DrinkMode.Hold && si.Binding.Type == "gamepad" && si.Binding.Button == 3 && si.Binding.DeviceName == "", "import v3 : ancien format");
        var v3k = JObject.Parse("{\"input_mode\":\"keyboard\",\"assigned_key\":\"Space\"}");
        si = S(); DrinkAppImport.Apply(v3k, si);
        T.Ok(si.Binding.Key == 0x20, "import v3 : touche espace");
        si = S(); T.Ok(DrinkAppImport.Apply(JObject.Parse("{\"dose_ms\":\"abc\",\"binding\":{\"type\":\"keyboard\",\"key\":\"???\"}}"), si).Count == 0 && !si.Binding.IsSet, "import : valeurs invalides ignorees");

        // ---- touches
        T.Ok(KeyNames.ToVk("a") == 0x41 && KeyNames.ToVk("7") == 0x37 && KeyNames.ToVk("F12") == 0x7B && KeyNames.ToVk("num 3") == 0x63 && KeyNames.ToVk("") == 0, "noms de touches -> codes");
        T.Ok(KeyNames.Name(0x41) == "A" && KeyNames.Name(0x70) == "F1" && KeyNames.Name(0x20) == "Space" && KeyNames.Name(0x62) == "Pavé num. 2", "codes -> noms");

        // ---- volants / button box : boutons virtuels, croix, impulsions courtes
        T.Ok(DrinkPads.PovDirs(-1) == 0 && DrinkPads.PovDirs(65535) == 0 && DrinkPads.PovDirs(0) == 1 && DrinkPads.PovDirs(9000) == 2 && DrinkPads.PovDirs(18000) == 4 && DrinkPads.PovDirs(27000) == 8, "croix : centre et 4 directions");
        T.Ok(DrinkPads.PovDirs(4500) == 3 && DrinkPads.PovDirs(31500) == 9, "croix : diagonales = deux directions");
        T.Ok(DrinkPads.PovPrimary(4400) == 0 && DrinkPads.PovPrimary(4600) == 1 && DrinkPads.PovPrimary(35000) == 0 && DrinkPads.PovPrimary(-1) == -1, "croix : direction la plus proche");
        T.Ok(DrinkPads.ButtonText(0) == "Bouton 1" && DrinkPads.ButtonText(127) == "Bouton 128" && DrinkPads.ButtonText(130) == "Croix bas" && DrinkPads.ButtonText(128 + 4 + 3) == "Croix 2 gauche", "noms des boutons et croix");
        var pb = new DrinkPadButtons();
        var none = new bool[128]; var povC = new[] { -1, -1, -1, -1 };
        pb.SetState(none, povC); pb.Baseline();
        pb.ApplyUpdate(48 + 5, 0x80); pb.ApplyUpdate(48 + 5, 0);         // encodeur : appui + relache entre deux lectures
        pb.SetState(none, povC);
        T.Ok(pb.Down(5) && pb.FirstNewPress() == 5, "impulsion courte (buffer) : vue et apprise");
        pb.EndCycle(); pb.SetState(none, povC);
        T.Ok(!pb.Down(5) && pb.FirstNewPress() == -1, "impulsion consommee au cycle suivant");
        var held = new bool[128]; held[3] = true; held[20] = true;
        pb = new DrinkPadButtons(); pb.SetState(held, povC); pb.Baseline();
        T.Ok(pb.FirstNewPress() == -1, "boutons deja enfonces (interrupteurs du volant) : pas appris");
        held = (bool[])held.Clone(); held[9] = true; pb.SetState(held, povC);
        T.Ok(pb.FirstNewPress() == 9 && pb.Down(3), "nouvel appui appris, interrupteur toujours vu enfonce");
        pb = new DrinkPadButtons(); pb.SetState(none, povC); pb.Baseline();
        pb.SetState(none, new[] { 8800, -1, -1, -1 });
        T.Ok(pb.FirstNewPress() == 129 && pb.Down(129), "croix droite apprise (128 + droite)");
        pb.EndCycle(); pb.SetState(none, new[] { 4500, -1, -1, -1 });
        T.Ok(pb.Down(128) && pb.Down(129), "diagonale : haut et droite enfonces");
        pb = new DrinkPadButtons(); pb.SetState(none, povC); pb.Baseline();
        pb.ApplyUpdate(36, 27000); pb.ApplyUpdate(36, -1); pb.SetState(none, povC);
        T.Ok(pb.FirstNewPress() == 128 + 4 + 3, "croix 2 : impulsion gauche (buffer) apprise");
        pb.ApplyUpdate(47, 0x80); pb.ApplyUpdate(176, 0x80); pb.ApplyUpdate(0, 0x80);
        T.Ok(true, "offsets hors boutons / croix ignores sans erreur");

        // ---- choix du peripherique
        Guid gA = Guid.NewGuid(), gB = Guid.NewGuid(), gC = Guid.NewGuid(), pBox = Guid.NewGuid(), pWheel = Guid.NewGuid();
        var pads = new List<DrinkPadInfo> {
            new DrinkPadInfo { Instance = gA, Product = pWheel, Name = "FANATEC Podium Wheel Base DD1" },
            new DrinkPadInfo { Instance = gB, Product = pBox, Name = "Arduino Leonardo" },
            new DrinkPadInfo { Instance = gC, Product = pBox, Name = "Arduino Leonardo" } };
        DrinkPads.AssignOrdinals(pads);
        T.Ok(pads[0].Ordinal == 0 && pads[1].Ordinal == 0 && pads[2].Ordinal == 1 && pads[2].Label == "Arduino Leonardo #2", "deux button box identiques : rangs 1 et 2");
        var bC = new DrinkBinding { Type = "gamepad", DeviceGuid = gC.ToString(), ProductGuid = pBox.ToString(), DeviceName = "Arduino Leonardo", Ordinal = 1, Button = 4 };
        T.Ok(DrinkPads.Match(bC, pads) == 2, "instance exacte");
        var moved = new List<DrinkPadInfo> { pads[0], pads[1], new DrinkPadInfo { Instance = Guid.NewGuid(), Product = pBox, Name = "Arduino Leonardo" } };
        DrinkPads.AssignOrdinals(moved);
        T.Ok(DrinkPads.Match(bC, moved) == 2, "box changee de port USB : retrouvee par modele + rang");
        T.Ok(DrinkPads.Match(bC, new List<DrinkPadInfo> { pads[0] }) == -1, "box debranchee : absente (pas de repli sur le volant)");
        var only1 = new List<DrinkPadInfo> { pads[0], pads[1] };
        T.Ok(DrinkPads.Match(bC, only1) == -1, "box #2 debranchee : pas de repli sur la box #1 identique");
        var imp = new DrinkBinding { Type = "gamepad", DeviceName = "Podium Wheel Base", Button = 2 };
        T.Ok(DrinkPads.Match(imp, pads) == 0, "reglage repris de l'appli : nom approchant");
        var anon = new DrinkBinding { Type = "gamepad", Button = 2 };
        T.Ok(DrinkPads.Match(anon, pads) == -1 && DrinkPads.Match(anon, new List<DrinkPadInfo> { pads[1] }) == 0, "ancien reglage sans nom : seulement s'il n'y a qu'un peripherique");
        T.Ok(bC.Text == "Bouton 5 de « Arduino Leonardo #2 »" && new DrinkBinding { Type = "gamepad", Button = 130, DeviceName = "DD1" }.Text == "Croix bas de « DD1 »", "texte du declencheur");
        T.Ok(!new DrinkBinding { Type = "gamepad", Button = 144 }.IsSet && new DrinkBinding { Type = "gamepad", Button = 143 }.IsSet, "bornes des boutons virtuels");
        var old = new DrinkSettings { Binding = new DrinkBinding { Type = "gamepad", Button = 1, ProductGuid = null, Ordinal = -3 } }; old.Sanitize();
        T.Ok(old.Binding.ProductGuid == "" && old.Binding.Ordinal == 0, "anciens reglages (sans modele / rang) corriges");

        // ---- bornes
        var bad = new DrinkSettings { DoseMs = 1, Speed = 999, MlPerS = double.NaN, ReminderMin = -5, Binding = null, Mode = (DrinkMode)9, TodayS = -1 };
        bad.Sanitize();
        T.Ok(bad.DoseMs == 500 && bad.Speed == 255 && bad.MlPerS == 0 && bad.ReminderMin == 0 && bad.Binding != null && bad.Mode == DrinkMode.OnePush && bad.TodayS == 0, "reglages hors bornes corriges");
    }
}
