using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avix.DashLeds.Core;
using Avix.Wind.Core;
using Newtonsoft.Json;
using LB = Avix.LightBox.Core;

static class T
{
    static int total, fails;
    public static void Ok(bool c, string what) { total++; if (!c) { fails++; Console.WriteLine("ECHEC : " + what); } }
    public static void Near(double a, double b, double tol, string what) { Ok(Math.Abs(a - b) <= tol, what + " (obtenu " + a + ", attendu " + b + ")"); }
    public static int Result() { Console.WriteLine("Modules2 : " + total + " verifications, " + fails + " echec(s)"); return fails == 0 ? 0 : 1; }
}

static class Program
{
    static DashSettings DS() { var s = new DashSettings(); s.Sanitize(); return s; }

    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--preview") { Preview(args[1]); return 0; }
        WindDefaultsTests(); WindSpeedTests(); WindBendForcedCorrTests(); WindProtocolTests();
        LayoutTests(); ShiftTests(); PriorityTests(); BlinkTests(); StartupTests(); EngineTests(); AnyLedCountTests(); JsonTests();
        LightBoxTests(); LightBoxCustomTests.Run(); LightBoxStudioTests.Run(); DrinkTests.Run(); TrackMapV12Tests.Run();
        return T.Result();
    }

    // ============================================================ WIND v2 (ShakeIt Wind)
    static WindSettings WS() { var s = new WindSettings(); s.TwoFans = false; s.Sanitize(); return s; }   // les tests historiques couvrent les 3 canaux du moteur   // defauts = profil du client : repos 0 %, vitesse 0-68 %, auto 264, courbure 100, correction
    static WindFrame Fr(double t, double speed) { return new WindFrame { Time = t, GameRunning = true, SpeedKmh = speed, EngineOn = true, Game = "G", Car = "C" }; }
    static WindOutput Run(WindSettings s, params WindFrame[] frames) { var e = new WindEngine(s); WindOutput o = null; foreach (var f in frames) o = e.Update(f); return o; }

    static void WindDefaultsTests()
    {
        var s = WS();
        T.Ok(s.Version == 2 && s.Enabled && s.IdleEnabled && s.IdlePct == 0 && s.SpeedEnabled && s.MinPct == 0 && s.MaxPct == 68, "defauts = profil du client");
        T.Ok(s.MaxSpeedAuto && s.MaxSpeedStart == 264 && s.BendEnabled && s.BendPct == 100 && !s.SuctionEnabled && !s.ForcedEnabled && s.CorrEnabled && s.CorrSpeed && s.CorrIdle && s.SmoothSeconds == 0, "defauts (suite)");
        T.Ok(s.CorrPoints.Count == 6 && s.CorrPoints[1].X == 20 && s.CorrPoints[1].Y == 35 && s.CorrPoints[4].Y == 72, "courbe de correction par defaut 0/20/40/60/80/100 -> 0/35/47/55/72/100");
        var bad = new WindSettings { Version = 2, MinPct = 500, MaxPct = -3, IdlePct = double.NaN, BendPct = 7000, MaxSpeedStart = 0, ForcedPct = -1, SmoothSeconds = double.PositiveInfinity, Port = null, CorrPoints = null, MeasuredMax = null };
        bad.Sanitize();
        T.Ok(bad.MinPct == 100 && bad.MaxPct >= bad.MinPct && bad.IdlePct == 0 && bad.BendPct == 100 && bad.MaxSpeedStart == 20 && bad.ForcedPct == 0 && bad.SmoothSeconds == 0 && bad.Port == "" && bad.CorrPoints.Count == 6 && bad.MeasuredMax != null, "valeurs hors bornes corrigees");
        // migration v1 -> v2 (fichier v1 reel : champs de la courbe gamma, pas de Version)
        string v1 = "{\"Enabled\":false,\"Mode\":1,\"Port\":\"COM7\",\"StartSpeedKmh\":20,\"FullSpeedKmh\":220,\"Gamma\":1.5,\"MinPct\":15,\"MaxPct\":100,\"RampSeconds\":0.5,\"BalanceEnabled\":true,\"BalanceStrength\":0.4,\"InvertSides\":true,\"LateralFullG\":2,\"PwmMode\":0,\"FwKickMs\":300,\"Overrides\":[{\"Game\":\"x\"}]}";
        var m = JsonConvert.DeserializeObject<WindSettings>(v1); m.Sanitize();
        T.Ok(!m.Enabled && m.Mode == WindOutputMode.SimHubStandard && m.Port == "COM7" && m.InvertSides && m.LateralFullG == 2, "migration v1 : Enabled / Mode / Port / virage conserves");
        T.Ok(m.MinPct == 0 && m.MaxPct == 68 && m.Version == 2 && m.SmoothSeconds == 0 && m.CorrPoints.Count == 6, "migration v1 : vent repart des defauts v2 (min 0, max 68, pas de lissage)");
        var again = JsonConvert.DeserializeObject<WindSettings>(JsonConvert.SerializeObject(m)); again.MinPct = 5; again.Sanitize();
        T.Ok(again.MinPct == 5 && again.CorrPoints.Count == 6 && again.Version == 2, "v2 relu : reglages gardes, courbe non doublee");
        var junk = JsonConvert.DeserializeObject<WindSettings>("{\"Version\":2,\"Mode\":42,\"CorrPoints\":[null,{\"X\":50,\"Y\":10}],\"MeasuredMax\":{\"a|b\":1e9,\"c|d\":300}}"); junk.Sanitize();
        T.Ok(junk.Mode == WindOutputMode.Serial && junk.CorrPoints.Count == 6 && !junk.MeasuredMax.ContainsKey("a|b") && junk.MeasuredMax["c|d"] == 300, "fichier abime : corrige");
    }

    static void WindSpeedTests()
    {
        var s = WS(); s.CorrEnabled = false;                       // puissance brute
        T.Near(Run(s, Fr(0, 0)).Left, 0, 0, "a l'arret : 0");
        T.Near(Run(s, Fr(0, 132)).Target, 34, 1e-9, "132 km/h sur 264 : mi-plage (0-68) = 34 %");
        T.Near(Run(s, Fr(0, 264)).Left, 68, 1e-9, "vitesse max : 68 %");
        T.Near(Run(s, Fr(0, 400)).Left, 68, 1e-9, "au-dela : plafonne au maximum");
        var o = Run(s, Fr(0, 132)); T.Ok(o.Left == o.Center && o.Center == o.Right && o.Reason == "" && o.InRace, "symetrique en ligne droite");
        var mm = WS(); mm.CorrEnabled = false; mm.MinPct = 20; mm.MaxPct = 80;
        T.Near(Run(mm, Fr(0, 132)).Target, 50, 1e-9, "plage 20-80 : mi-vitesse = 50 %"); T.Near(Run(mm, Fr(0, 3)).Target, 20 + 60 * 3.0 / 264, 1e-9, "des qu'on roule : min + ...");
        T.Near(Run(mm, Fr(0, 0)).Target, 0, 0, "arret sans cockpit : ventilos arretes meme avec min = 20");
        T.Near(Run(mm, Fr(0, -132)).Target, 50, 1e-9, "marche arriere : valeur absolue");
        T.Near(Run(mm, Fr(0, double.NaN)).Target, 0, 0, "NaN -> 0"); T.Near(Run(mm, Fr(0, double.PositiveInfinity)).Target, 0, 0, "infini -> 0");
        // vitesse max manuelle
        var man = WS(); man.CorrEnabled = false; man.MaxSpeedAuto = false; man.MaxSpeedManual = 100;
        T.Near(Run(man, Fr(0, 50)).Target, 34, 1e-9, "manuel 100 km/h : 50 km/h = mi-plage"); T.Near(Run(man, Fr(0, 300)).Left, 68, 1e-9, "manuel : plafonne");
        // vitesse max automatique : plancher 264, puis suit la vitesse mesuree
        var au = WS(); au.CorrEnabled = false; var e = new WindEngine(au);
        var a1 = e.Update(Fr(0, 200)); T.Ok(a1.UsedMax == 264 && a1.MeasuredMax == 200, "auto : mesuree 200 / utilisee 264");
        var a2 = e.Update(Fr(0.1, 330)); T.Ok(a2.MeasuredMax == 330 && a2.UsedMax == 330 && Math.Abs(a2.Left - 68) < 1e-9, "auto : suit la vitesse max mesuree (330)");
        var a3 = e.Update(Fr(0.2, 165)); T.Near(a3.Left, 34, 1e-9, "auto : 165 sur 330 = mi-plage"); T.Ok(a3.MeasuredMax == 330, "la mesure ne redescend pas");
        T.Ok(au.MeasuredMax["G|C"] == 330 && e.MeasuredDirty, "mesure enregistree par jeu|voiture");
        var f2 = Fr(0.3, 100); f2.Car = "autre"; T.Ok(e.Update(f2).MeasuredMax == 100, "autre voiture : mesure separee");
        e.Update(Fr(0.35, 10)); e.ResetMeasured(); T.Ok(e.Update(Fr(0.4, 10)).MeasuredMax == 10, "reinitialisation : repart de la vitesse courante");
        var e3 = new WindEngine(WS()); var pit = Fr(0, 1e6); T.Ok(e3.Update(pit).MeasuredMax == 0, "vitesse aberrante non memorisee");
        // mesure rechargee depuis les reglages
        var au2 = WS(); au2.MeasuredMax["G|C"] = 300; T.Ok(new WindEngine(au2).Update(Fr(0, 10)).UsedMax == 300, "mesure rechargee");
        // cockpit
        var ck = WS(); ck.CorrEnabled = false; ck.MinPct = 15; ck.CockpitMode = true;
        T.Near(Run(ck, Fr(0, 0)).Target, 15, 1e-9, "cockpit : moteur allume a l'arret = min");
        var off = Fr(0, 0); off.EngineOn = false; T.Near(Run(ck, off).Target, 0, 0, "cockpit : moteur eteint a l'arret = 0");
        var mv = Fr(0, 50); mv.EngineOn = false; T.Ok(Run(ck, mv).Target > 15, "en roulant le moteur n'importe pas");
        var c0 = WS(); c0.CorrEnabled = false; c0.CockpitMode = true; T.Ok(!c0.CockpitEffective && Run(c0, Fr(0, 0)).Target == 0, "cockpit indisponible si min = 0");
        // canaux de vent vitesse
        var ch = WS(); ch.CorrEnabled = false; ch.SpeedC = false; o = Run(ch, Fr(0, 264)); T.Ok(o.Center == 0 && o.Left == 68 && o.Right == 68, "canaux actifs du vent vitesse");
        var cg = WS(); cg.CorrEnabled = false; cg.ChanLeft = false; o = Run(cg, Fr(0, 264)); T.Ok(o.Left == 0 && o.Right == 68, "canal G desactive globalement");
        var off2 = WS(); off2.SpeedEnabled = false; T.Ok(Run(off2, Fr(0, 264)).Left == 0, "vent vitesse desactive");
        // hors course = repos, coupures
        var rest = WS(); rest.IdlePct = 30; rest.CorrEnabled = false;
        foreach (var c in new[] { "menu", "pause", "replay", "stop" })
        {
            var f = Fr(0, 200); if (c == "menu") f.InMenu = true; if (c == "pause") f.Paused = true; if (c == "replay") f.Replay = true; if (c == "stop") f.GameRunning = false;
            o = Run(rest, f); T.Ok(o.Left == 30 && o.Center == 30 && o.Right == 30 && !o.InRace && o.Reason != "", "hors course (" + c + ") : vent au repos 30 %");
        }
        var rz = WS(); o = Run(rz, Fr(0, 200), Fr(0.1, 200) ); var fz = Fr(0.2, 200); fz.Paused = true; T.Ok(Run(rz, fz).Left == 0, "repos = 0 % (profil du client) : coupe en pause");
        var rs = WS(); rs.IdlePct = 30; rs.CorrEnabled = false; rs.IdleC = false; var fs = Fr(0, 0); fs.GameRunning = false; o = Run(rs, fs); T.Ok(o.Left == 30 && o.Center == 0 && o.Right == 30, "canaux actifs du repos");
        rs.IdleEnabled = false; T.Ok(Run(rs, fs).Left == 0, "repos desactive");
        var dis = WS(); dis.Enabled = false; o = Run(dis, Fr(0, 200)); T.Ok(o.Left == 0 && o.Center == 0 && o.Right == 0 && o.Reason == "Desactive", "global desactive : tout a 0");
        var ps = WS(); ps.CutInPits = true; ps.CorrEnabled = false; var fp = Fr(0, 200); fp.InPit = true; T.Ok(Run(ps, fp).Left == 0 && Run(ps, fp).Reason == "Stands", "option stands");
        var ps2 = WS(); ps2.CorrEnabled = false; T.Ok(Run(ps2, fp).Left > 0, "stands : vent maintenu par defaut (comme ShakeIt)");
        // lissage facultatif
        var sm = WS(); sm.CorrEnabled = false; sm.SmoothSeconds = 1; var es = new WindEngine(sm); es.Update(Fr(0, 264)); o = es.Update(Fr(0.1, 264)); T.Near(o.Left, 10, 1e-6, "lissage 1 s : 10 % apres 0.1 s");
        o = es.Update(Fr(100, 264)); T.Ok(o.Left <= 60.0001 && o.Left > 10, "trou de donnees : pas de saut (dt borne a 0.5 s)");
        T.Ok(Run(WS(), Fr(0, 264)).Left > 0, "sans lissage la consigne est directe");
    }

    static void WindBendForcedCorrTests()
    {
        // courbure
        double l, r;
        WindCurve.Bend(50, 0, 100, 68, out l, out r); T.Ok(l == 50 && r == 50, "courbure neutre");
        WindCurve.Bend(30, 1, 100, 100, out l, out r); T.Near(l, 60, 1e-9, "courbure 100 % a droite : gauche double"); T.Near(r, 0, 1e-9, "droite tombe a 0");
        WindCurve.Bend(30, 1, 50, 100, out l, out r); T.Near(l, 45, 1e-9, "intensite 50 %"); T.Near(r, 15, 1e-9, "intensite 50 % (droite)");
        WindCurve.Bend(60, 1, 100, 68, out l, out r); T.Ok(l == 68 && r == 0, "plafonne au maximum de la plage");
        WindCurve.Bend(30, -1, 100, 100, out l, out r); T.Ok(l == 0 && r == 60, "virage a gauche : droite plus fort");
        WindCurve.Bend(30, 9, 100, 100, out l, out r); T.Ok(l == 60, "lateral borne a 1"); WindCurve.Bend(30, 1, 0, 100, out l, out r); T.Ok(l == 30 && r == 30, "intensite 0");
        var s = WS(); s.CorrEnabled = false; s.BendPct = 100; s.LateralDeadzone = 0; s.LateralFullG = 1;
        var f = Fr(0, 132); f.LateralRaw = 1.0; var o = Run(s, f);
        T.Ok(o.Left > o.Right && o.Center == o.Target && o.Lateral > 0.99, "virage a droite : G > D, centre inchange");
        f.LateralRaw = -1.0; o = Run(s, f); T.Ok(o.Right > o.Left && o.Center == o.Target, "virage a gauche : D > G");
        s.InvertSides = true; f.LateralRaw = 1.0; o = Run(s, f); T.Ok(o.Right > o.Left, "inversion");
        s.InvertSides = false; s.BendEnabled = false; o = Run(s, f); T.Ok(o.Left == o.Right, "courbure desactivee");
        s.BendEnabled = true; f.LateralRaw = null; f.YawRateDegPerSec = null; o = Run(s, f); T.Ok(o.Left == o.Right, "pas de donnee laterale : symetrique");
        f.YawRateDegPerSec = 40; s.YawFullDegPerSec = 40; o = Run(s, f); T.Ok(o.Left > o.Right, "repli sur le lacet");
        var st = Run(s, Fr(0, 0)); T.Ok(st.Left == 0, "courbure sans vent : 0");
        var ls = WS(); ls.BalanceSource = LateralSource.LateralG; ls.LateralFullG = 2; ls.LateralDeadzone = 0.1;
        T.Near(WindCurve.LateralNorm(0.1, null, ls), 0, 0, "zone morte"); T.Near(WindCurve.LateralNorm(2, null, ls), 1, 1e-9, "plein G"); T.Near(WindCurve.LateralNorm(-9, null, ls), -1, 1e-9, "borne -1");
        ls.LateralUnit = LateralUnit.MetersPerSecond2; T.Near(WindCurve.LateralNorm(19.6133, null, ls), 1, 1e-6, "m/s2 -> G"); T.Near(WindCurve.LateralNorm(double.NaN, null, ls), 0, 0, "NaN");
        // vent force
        var fo = WS(); fo.CorrEnabled = false; fo.ForcedEnabled = true; fo.ForcedC = true; fo.ForcedPct = 80;
        o = Run(fo, Fr(0, 132)); T.Ok(o.Center == 80 && o.Left == o.Target && o.Right == o.Target, "force : le centre prend 80 %, G/D suivent la vitesse");
        o = Run(fo, Fr(0, 0)); T.Ok(o.Center == 80 && o.Left == 0, "force : ignore la vitesse (arret)");
        var fz = Fr(0, 0); fz.GameRunning = false; T.Ok(Run(fo, fz).Center == 80, "force : aussi hors course");
        fo.ForcedL = fo.ForcedR = true; fo.ForcedPct = 100; o = Run(fo, Fr(0, 10)); T.Ok(o.Left == 100 && o.Center == 100 && o.Right == 100, "force sur G C D");
        fo.ChanCenter = false; T.Ok(Run(fo, Fr(0, 10)).Center == 0, "canal desactive prioritaire sur le force");
        fo.ForcedEnabled = false; T.Ok(Run(fo, Fr(0, 0)).Center == 0, "force desactive");
        var dis = WS(); dis.ForcedEnabled = true; dis.ForcedL = true; dis.Enabled = false; T.Ok(Run(dis, Fr(0, 0)).Left == 0, "global desactive > force");
        // montage 2 ventilos (defaut du produit) : le centre reste a 0 quoi qu'on demande
        var tf = new WindSettings(); tf.Sanitize(); tf.CorrEnabled = false; tf.ForcedEnabled = true; tf.ForcedC = tf.ForcedL = tf.ForcedR = true; tf.ForcedPct = 60;
        o = Run(tf, Fr(0, 100)); T.Ok(tf.TwoFans && o.Center == 0 && o.Left == 60 && o.Right == 60, "2 ventilos : centre toujours 0, G et D normaux");
        tf.CenterOnSides = true; tf.ForcedL = tf.ForcedR = false; o = Run(tf, Fr(0, 0)); T.Ok(o.Center == 0 && o.Left == 0 && o.Right == 0, "2 ventilos : le centre n'est pas reporte sur G et D");

        // centre sur les cotes (pas de 3e ventilo)
        var cs = WS(); cs.CorrEnabled = false; cs.CenterOnSides = true; cs.BendEnabled = false; cs.ForcedEnabled = true; cs.ForcedC = true; cs.ForcedPct = 70;
        o = Run(cs, Fr(0, 0)); T.Ok(o.Left == 70 && o.Right == 70 && o.Center == 70, "centre aussi sur G et D");
        o = Run(cs, Fr(0, 264)); T.Ok(o.Left == 70 && o.Right == 70, "au plus fort des deux (70 > 68)");
        // courbe de correction (PCHIP)
        var pts = WindSettings.DefaultCorrection();
        T.Near(ResponseCurve.Eval(pts, 0), 0, 1e-9, "correction 0 -> 0"); T.Near(ResponseCurve.Eval(pts, 20), 35, 1e-9, "20 -> 35"); T.Near(ResponseCurve.Eval(pts, 40), 47, 1e-9, "40 -> 47");
        T.Near(ResponseCurve.Eval(pts, 60), 55, 1e-9, "60 -> 55"); T.Near(ResponseCurve.Eval(pts, 80), 72, 1e-9, "80 -> 72"); T.Near(ResponseCurve.Eval(pts, 100), 100, 1e-9, "100 -> 100");
        double prev = -1; bool mono = true, inb = true;
        for (double x = 0; x <= 100; x += 0.25) { double y = ResponseCurve.Eval(pts, x); if (y < prev - 1e-9) mono = false; if (y < 0 || y > 100) inb = false; prev = y; }
        T.Ok(mono && inb, "interpolation douce : monotone, sans depassement");
        double a = ResponseCurve.Eval(pts, 29.99), b = ResponseCurve.Eval(pts, 30.01); T.Ok(Math.Abs(a - b) < 0.1 && a > 35 && a < 47, "continue entre les points");
        var two = new List<CurvePoint> { new CurvePoint(0, 0), new CurvePoint(100, 50) }; T.Near(ResponseCurve.Eval(two, 50), 25, 1e-9, "2 points : droite");
        var weird = ResponseCurve.Normalize(new List<CurvePoint> { new CurvePoint(80, 20), new CurvePoint(10, 200), new CurvePoint(10, 5), new CurvePoint(double.NaN, 3), null, new CurvePoint(-5, -5) });
        T.Ok(weird.Count == 3 && weird[0].X == 0 && weird[1].X == 10 && weird[1].Y == 5 && weird[2].X == 80, "points tries / bornes / dedoublonnes");
        T.Ok(ResponseCurve.Normalize(new List<CurvePoint> { new CurvePoint(5, 5) }).Count == 6, "moins de 2 points : courbe par defaut");
        T.Near(ResponseCurve.Eval(pts, double.NaN), 0, 0, "NaN");
        // correction dans le moteur
        var c1 = WS(); o = Run(c1, Fr(0, 264)); T.Ok(o.Left > 60 && o.Left < 68.0001, "correction appliquee au vent vitesse (68 % -> ~" + Math.Round(o.Left, 1) + ")");
        c1.CorrSpeed = false; T.Near(Run(c1, Fr(0, 264)).Left, 68, 1e-9, "correction non appliquee a la vitesse");
        var c2 = WS(); c2.IdlePct = 20; var fz2 = Fr(0, 0); fz2.GameRunning = false; T.Near(Run(c2, fz2).Left, 35, 1e-9, "correction appliquee au repos (20 -> 35)");
        c2.CorrIdle = false; T.Near(Run(c2, fz2).Left, 20, 1e-9, "correction non appliquee au repos");
        c2.CorrIdle = true; c2.CorrEnabled = false; T.Near(Run(c2, fz2).Left, 20, 1e-9, "correction desactivee");
        var c3 = WS(); T.Ok(Run(c3, Fr(0, 0)).Left == 0, "0 reste 0 avec la correction");
        var c4 = WS(); c4.ForcedEnabled = true; c4.ForcedL = true; c4.ForcedPct = 20; T.Near(Run(c4, Fr(0, 0)).Left, 20, 1e-9, "le vent force n'est pas corrige");
    }

    static void WindProtocolTests()
    {
        T.Ok(WindProtocol.PercentToByte(0) == 0 && WindProtocol.PercentToByte(100) == 255 && WindProtocol.PercentToByte(50) == 128, "pourcent -> octet");
        T.Ok(WindProtocol.PercentToByte(-5) == 0 && WindProtocol.PercentToByte(1e9) == 255 && WindProtocol.PercentToByte(double.NaN) == 0 && WindProtocol.PercentToByte(double.PositiveInfinity) == 0, "octet : hors bornes");
        T.Ok(WindProtocol.EncodeSetpoint(0, 0, 0) == "W,0,0,0*4B\n", "trame 0,0,0 (reference croisee avec le firmware) : " + WindProtocol.EncodeSetpoint(0, 0, 0).Trim());
        T.Ok(WindProtocol.EncodeSetpoint(100, 50, 0) == "W,255,128,0*" + WindProtocol.Checksum("W,255,128,0") + "\n", "trame 100/50/0");
        for (int a0 = 0; a0 <= 255; a0 += 15) for (int b0 = 0; b0 <= 255; b0 += 17) for (int c0 = 0; c0 <= 255; c0 += 51)
        {
            string line = WindProtocol.EncodeSetpoint(a0 / 2.55, b0 / 2.55, c0 / 2.55).TrimEnd('\n'); int x1, y1, z1;
            if (!(WindProtocol.TryParseSetpoint(line, out x1, out y1, out z1) && x1 == a0 && y1 == b0 && z1 == c0)) T.Ok(false, "aller-retour " + a0 + "," + b0 + "," + c0);
        }
        int x, y, z;
        T.Ok(!WindProtocol.TryParseSetpoint("W,10,20,30*00", out x, out y, out z), "mauvais checksum refuse");
        T.Ok(!WindProtocol.TryParseSetpoint("W,10,20", out x, out y, out z) && !WindProtocol.TryParseSetpoint("W,300,0,0", out x, out y, out z) && !WindProtocol.TryParseSetpoint("W,-1,0,0", out x, out y, out z) && !WindProtocol.TryParseSetpoint(null, out x, out y, out z), "lignes invalides refusees (dont le format v1 a 2 canaux)");
        T.Ok(WindProtocol.TryParseSetpoint("W,10,20,30", out x, out y, out z) && x == 10 && y == 20 && z == 30, "sans checksum accepte");
        string v;
        T.Ok(WindProtocol.TryParseHello("AVIXWIND,2", out v) && v == "2" && WindProtocol.IsCompatible(v), "hello v2");
        T.Ok(WindProtocol.TryParseHello("AVIXWIND,1", out v) && !WindProtocol.IsCompatible(v), "firmware v1 : refuse (a reflasher)");
        T.Ok(WindProtocol.TryParseHello("AVIXWIND,2\r", out v) && v == "2", "hello CR");
        T.Ok(!WindProtocol.TryParseHello("AVIXBB,2", out v) && !WindProtocol.TryParseHello("AVIXWINDX", out v) && !WindProtocol.TryParseHello(null, out v) && !WindProtocol.TryParseHello("", out v) && !WindProtocol.IsCompatible("abc") && !WindProtocol.IsCompatible(""), "hello d'un autre produit refuse");
        var snd = new WindSender();
        T.Ok(snd.ShouldSend(0, "a"), "premier envoi"); T.Ok(!snd.ShouldSend(10, "a"), "inchange : pas d'envoi"); T.Ok(snd.ShouldSend(12, "b"), "change : envoi immediat");
        T.Ok(snd.ShouldSend(12 + WindProtocol.KeepAliveMs, "b"), "renvoi toutes les 30 ms (>= 30 Hz)");
        T.Ok(1000.0 / WindProtocol.KeepAliveMs >= 30 && WindProtocol.KeepAliveMs * 10 < WindProtocol.FirmwareTimeoutMs, ">= 30 Hz et loin du delai de coupure du firmware");
        T.Ok(WindSafety.Guard(80, 0.1, true) == 80 && WindSafety.Guard(80, 1.5, true) == 0 && WindSafety.Guard(80, 0.1, false) == 0, "garde : frais / perime / liaison perdue");
        T.Ok(WindSafety.Guard(double.NaN, 0, true) == 0 && WindSafety.Guard(250, 0, true) == 100 && WindSafety.Guard(-3, 0, true) == 0, "garde : valeurs invalides");
    }

    // ============================================================ DASH LEDS
    static void LayoutTests()
    {
        var b = LedPresets.BuiltIn();
        Func<string, LedPreset> find = n => b.First(p => p.Name.StartsWith(n));
        T.Ok(find("Bandeau 32").Total == 32 && !find("Bandeau 32").NeedsCheck, "bandeau 32");
        T.Ok(find("Sticks 5").Total == 14 && !find("Sticks 5").NeedsCheck, "sticks 5\" = 14");
        T.Ok(find("Sticks 2x6").Total == 20, "sticks 2x6 = 20");
        T.Ok(b.Where(p => p.Name.StartsWith("Dash ")).All(p => p.NeedsCheck), "autres tailles marquees a verifier");
        T.Ok(b.All(p => p.Total >= 1 && p.Total <= 64), "presets <= 64 LED");
        var lay = LedLayout.Build(find("Bandeau 32"));
        T.Ok(lay.Left.Length == 8 && lay.Top.Length == 16 && lay.Right.Length == 8, "32 = 8+16+8");
        T.Ok(lay.Left[0] == 0 && lay.Top[0] == 8 && lay.Right[0] == 24 && lay.Right[7] == 31, "indices de cablage");
        T.Ok(lay.Path.Distinct().Count() == 32 && lay.Path.All(i => i >= 0 && i < 32), "parcours : chaque LED une fois");
        var rev = new LedPreset("t", false, new LedSegment(Side.Left, 4, true), new LedSegment(Side.Top, 3), new LedSegment(Side.Right, 2, true));
        var lr = LedLayout.Build(rev);
        T.Ok(lr.Left.SequenceEqual(new[] { 3, 2, 1, 0 }) && lr.Top.SequenceEqual(new[] { 4, 5, 6 }) && lr.Right.SequenceEqual(new[] { 8, 7 }), "segments inverses");
        var split = LedLayout.Build(new LedPreset("s", false, new LedSegment(Side.Top, 2), new LedSegment(Side.Left, 1), new LedSegment(Side.Top, 2)));
        T.Ok(split.Top.SequenceEqual(new[] { 0, 1, 3, 4 }) && split.Left.SequenceEqual(new[] { 2 }), "haut en deux troncons");
        T.Ok(LedPresets.Resolve("inconnu", null).Total > 0 && LedPresets.Resolve(null, null).Total > 0, "preset inconnu -> personnalise par defaut");
        T.Ok(LedLayout.Build(null).Total == 0 && LedLayout.Build(new LedPreset()).Total == 0, "preset vide : 0 LED sans erreur");
        var big = LedLayout.Build(new LedPreset("b", false, new LedSegment(Side.Top, 100), new LedSegment(Side.Left, 5)));
        T.Ok(big.Total == 64 && big.Left.Length == 0, "plafonne a 64");
        T.Ok(LedLayout.Build(new LedPreset("n", false, new LedSegment(Side.Top, -3), new LedSegment(Side.Left, 2))).Total == 2, "comptes negatifs ignores");
    }

    static DashFrame DF(double t, double rpm, double max = 8000) { return new DashFrame { Time = t, InGame = true, Rpm = rpm, MaxRpm = max, Gear = 3, StartupElapsed = -1, GreenElapsed = -1 }; }
    static int Lit(string[] colors, int[] idx) { return idx.Count(i => colors[i] != "#000000"); }

    static void ShiftTests()
    {
        var s = DS(); var lay = LedLayout.Build(s.ResolvePreset());
        var o = DashEffects.Render(lay, s, DF(0, 4000)); T.Ok(Lit(o.Colors, lay.Top) == 0 && o.ShiftPercent == 50, "50 % : rien");
        o = DashEffects.Render(lay, s, DF(0, 0.76 * 8000)); T.Ok(Lit(o.Colors, lay.Top) == 2, "juste apres le seuil : une paire (" + Lit(o.Colors, lay.Top) + ")");
        T.Ok(o.Colors[lay.Top[0]] != "#000000" && o.Colors[lay.Top[15]] != "#000000" && o.Colors[lay.Top[7]] == "#000000", "depuis les bords");
        int prev = 0; bool mono = true;
        for (double p = 0; p <= 96; p += 0.5) { int n = Lit(DashEffects.Render(lay, s, DF(0, p / 100 * 8000)).Colors, lay.Top); if (n < prev) mono = false; prev = n; }
        T.Ok(mono && prev == 16, "croissant jusqu'a toutes les LED");
        o = DashEffects.Render(lay, s, DF(0, 0.93 * 8000)); T.Ok(Lit(o.Colors, lay.Top) == 16, "93 % : toutes allumees");
        T.Ok(o.Colors[lay.Top[0]] == "#00FF00" && o.Colors[lay.Top[7]] == "#FF0000", "vert aux bords, rouge au centre : " + o.Colors[lay.Top[0]] + " " + o.Colors[lay.Top[7]]);
        var s2 = DS(); s2.ShiftFromEdges = false; o = DashEffects.Render(lay, s2, DF(0, 0.80 * 8000)); T.Ok(o.Colors[lay.Top[0]] != "#000000" && o.Colors[lay.Top[15]] == "#000000", "gauche -> droite");
        // zero / NaN / ref nulle
        o = DashEffects.Render(lay, s, DF(0, 0, 8000)); T.Ok(o.ShiftPercent == 0, "0 tr/min");
        o = DashEffects.Render(lay, s, DF(0, 5000, 0)); T.Ok(o.ShiftPercent == 0 && Lit(o.Colors, lay.Top) == 0, "regime max inconnu : eteint");
        o = DashEffects.Render(lay, s, DF(0, double.NaN)); T.Ok(o.ShiftPercent == 0, "NaN");
        o = DashEffects.Render(lay, s, DF(0, 20000, 8000)); T.Ok(o.ShiftPercent == 100, "au-dela du max : 100");
        // ligne rouge + par rapport
        var s3 = DS(); s3.UseRedlineRpm = true; var f = DF(0, 7000); f.RedlineRpm = 7000; T.Ok(DashEffects.ShiftPercent(f, s3) == 100, "ligne rouge");
        s3.PerGearRpm = "3=10000; 2=bad;x"; f.Gear = 3; T.Near(DashEffects.ShiftPercent(f, s3), 70, 1e-9, "par rapport"); f.Gear = 4; T.Near(DashEffects.ShiftPercent(f, s3), 100, 1e-9, "rapport non liste");
        f.Gear = int.MinValue; T.Near(DashEffects.ShiftPercent(f, s3), 100, 1e-9, "rapport inconnu");
        // clignotement du dernier palier
        var on = new List<bool>(); for (double t = 0; t < 1; t += 0.01) on.Add(Lit(DashEffects.Render(lay, s, DF(t, 0.99 * 8000)).Colors, lay.Top) > 0);
        T.Ok(on.Contains(true) && on.Contains(false), "palier final clignote");
    }

    static void PriorityTests()
    {
        var s = DS(); var lay = LedLayout.Build(s.ResolvePreset()); int[] sides = lay.Sides;
        var f = DF(0, 0.99 * 8000); f.PitLimiter = true; var o = DashEffects.Render(lay, s, f);
        T.Ok(o.Phase == DashPhase.PitLimiter, "phase limiteur");
        T.Ok(o.Colors[lay.Top[0]] == "#FF6000" && !o.Colors.Contains("#2040FF"), "limiteur > shift");
        f.Time = 0.3; o = DashEffects.Render(lay, s, f); T.Ok(Lit(o.Colors, lay.Top) == 0, "limiteur clignote (eteint a 0.3 s)");
        // drapeaux
        f = DF(0, 1000); f.FlagYellow = true; o = DashEffects.Render(lay, s, f);
        T.Ok(sides.All(i => o.Colors[i] == "#FFD000") && Lit(o.Colors, lay.Top) == 0, "jaune sur les cotes seulement");
        f.FlagBlue = true; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#FFD000", "jaune > bleu");
        f.FlagRed = true; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#FF0000", "rouge > jaune");
        f = DF(0, 1000); f.FlagBlue = true; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#0040FF", "bleu");
        f = DF(0, 1000); f.FlagCheckered = true; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] != o.Colors[sides[1]], "damier alterne");
        f = DF(0, 1000); f.FlagGreen = true; f.GreenElapsed = 1; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#00FF00", "vert");
        f.GreenElapsed = 10; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#000000", "vert expire");
        // carburant sous drapeau
        f = DF(0, 1000); f.FuelLaps = 1.2; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#FF8000", "alerte carburant");
        f.FlagYellow = true; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#FFD000", "drapeau > carburant");
        f = DF(0, 1000); f.FuelLaps = 10; f.FuelPercent = 50; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#000000", "pas d'alerte");
        f = DF(0, 1000); f.FuelPercent = 5; o = DashEffects.Render(lay, s, f); T.Ok(o.Colors[sides[0]] == "#FF8000", "alerte %");
        var s2 = DS(); s2.TimeAlertSeconds = 120; f = DF(0, 1000); f.SessionTimeLeft = 90; o = DashEffects.Render(lay, s2, f); T.Ok(o.Colors[sides[0]] == "#FF8000", "alerte temps");
        // priorite globale : demarrage > tout
        f = DF(0, 7900); f.PitLimiter = true; f.FlagRed = true; f.StartupElapsed = 0.5; o = DashEffects.Render(lay, s, f); T.Ok(o.Phase == DashPhase.Startup, "demarrage prioritaire");
        // desactivations
        var s3 = DS(); s3.FlagsEnabled = false; s3.FuelEnabled = false; s3.ShiftEnabled = false; s3.PitEnabled = false; f = DF(0, 7900); f.FlagRed = true; f.PitLimiter = true;
        o = DashEffects.Render(lay, s3, f); T.Ok(!o.Colors.Any(c => c != "#000000"), "tout desactive : eteint");
        // repos
        f = DF(0, 0); f.InGame = false; o = DashEffects.Render(lay, s, f); T.Ok(o.Phase == DashPhase.Idle && o.Colors.Any(c => c != "#000000"), "repos : respiration");
        var s4 = DS(); s4.Idle = IdleMode.Off; o = DashEffects.Render(lay, s4, f); T.Ok(o.Phase == DashPhase.Off && !o.Colors.Any(c => c != "#000000"), "repos eteint");
        var s5 = DS(); s5.Enabled = false; f.InGame = true; o = DashEffects.Render(lay, s5, f); T.Ok(!o.Colors.Any(c => c != "#000000"), "module desactive");
        // luminosite
        var s6 = DS(); s6.Brightness = 50; f = DF(0, 0.93 * 8000); o = DashEffects.Render(lay, s6, f); T.Ok(o.Colors[lay.Top[0]] == "#008000", "luminosite 50 % : " + o.Colors[lay.Top[0]]);
        s6.Brightness = 0; o = DashEffects.Render(lay, s6, f); T.Ok(!o.Colors.Any(c => c != "#000000"), "luminosite 0");
        // idle respiration varie dans le temps et reste doux
        var s7 = DS(); var vals = new List<int>(); f = DF(0, 0); f.InGame = false;
        for (double t = 0; t < 4; t += 0.25) { f.Time = t; vals.Add(Rgb.Parse(DashEffects.Render(lay, s7, f).Colors[0], Rgb.Black).R); }
        T.Ok(vals.Max() > vals.Min() && vals.Max() <= 0xC1 * 0.2 + 1, "respiration douce <= 20 %");
    }

    static void BlinkTests()
    {
        foreach (double hz in new[] { 0.5, 1, 2, 3, 10, 100, 1e9 })
        {
            int tr = 0; bool prev = DashEffects.BlinkOn(0, hz);
            for (int i = 1; i <= 10000; i++) { bool c = DashEffects.BlinkOn(i / 1000.0, hz); if (c && !prev) tr++; prev = c; }
            T.Ok(tr <= 30, "clignotement demande " + hz + " Hz -> " + tr / 10.0 + " Hz sur 10 s (<= 3)");
        }
        T.Ok(DashEffects.BlinkOn(1, 0) && DashEffects.BlinkOn(double.NaN, 2), "frequence nulle / NaN : allume");
        var s = new DashSettings { BlinkHz = 50, PitBlinkHz = 99 }; s.Sanitize(); T.Ok(s.BlinkHz <= 3 && s.PitBlinkHz <= 3, "reglages bornes a 3 Hz");
    }

    static void StartupTests()
    {
        var s = DS(); var lay = LedLayout.Build(s.ResolvePreset()); double D = s.StartupSeconds;
        Func<double, string[]> at = t => { var f = DF(0, 0); f.StartupElapsed = t; return DashEffects.Render(lay, s, f).Colors; };
        var c0 = at(0.01); T.Ok(c0[lay.Path[0]] != "#000000" && Lit(c0, lay.Path) <= 2, "t=0 : la comete entre");
        var cm = at(0.2 * D); int n = Lit(cm, lay.Path); T.Ok(n >= 2 && n < lay.Total, "mi-comete : quelques LED (" + n + ")");
        var f2 = DF(0, 0); f2.StartupElapsed = D + 0.01; T.Ok(DashEffects.Render(lay, s, f2).Phase == DashPhase.Running, "apres la duree : retour normal");
        T.Ok(at(0.1).SequenceEqual(at(0.1)), "sans etat : meme t, meme resultat");
        var order = new List<int>(); for (double t = 0; t < 0.4 * D; t += 0.01) { var c = at(t); var litIdx = Enumerable.Range(0, lay.Path.Length).Where(k => c[lay.Path[k]] != "#000000").ToArray(); if (litIdx.Length > 0) order.Add(litIdx.Max()); }
        T.Ok(order.Zip(order.Skip(1), (a, b) => b >= a).All(x => x), "la tete avance dans le sens du cablage");
        var yellow = Rgb.Parse("#C1C107", Rgb.Black); bool onlyYellow = true;
        for (double t = 0; t < D; t += 0.02) foreach (var c in at(t)) { var p = Rgb.Parse(c, Rgb.Black); if (!p.IsBlack && !(p.R >= p.G && Math.Abs(p.R - p.G) <= 1 && p.B * 20 <= p.R + 20)) { onlyYellow = false; Console.WriteLine("couleur non jaune " + c + " a t=" + t); } }
        T.Ok(onlyYellow, "uniquement du jaune AVIX (a l'intensite pres)");
        // flashs <= 3 Hz
        int tr = 0; bool prev = false; for (double t = 0.65 * D; t < 0.9 * D; t += 0.002) { bool on = Lit(at(t), lay.Path) == lay.Total; if (on && !prev) tr++; prev = on; }
        T.Ok(tr == 2 && 2 / (0.25 * D) <= 3, "2 flashs, " + 2 / (0.25 * D) + " Hz max");
        var sm = new DashSettings { StartupSeconds = 0.1 }; sm.Sanitize(); T.Ok(sm.StartupSeconds >= 3, "duree minimale imposee");
        T.Ok(Lit(at(0.99 * D), lay.Path) == lay.Total && Rgb.Parse(at(0.995 * D)[0], Rgb.Black).R < 0x30, "fondu final");
    }

    static void EngineTests()
    {
        var s = DS(); var e = new DashEngine(s);
        var f = DF(0, 3000); f.InGame = false; e.Update(f);
        f = DF(1, 3000); var o = e.Update(f); T.Ok(o.Phase == DashPhase.Startup, "arrivee en piste : animation");
        f = DF(1 + s.StartupSeconds + 0.1, 3000); o = e.Update(f); T.Ok(o.Phase == DashPhase.Running, "puis course");
        f = DF(10, 3000); f.InGame = false; o = e.Update(f); T.Ok(o.Phase == DashPhase.Idle, "menu : repos");
        f = DF(11, 3000); o = e.Update(f); T.Ok(o.Phase == DashPhase.Startup, "retour en piste : animation");
        e.PlayStartup(30); f = DF(30.5, 3000); o = e.Update(f); T.Ok(o.Phase == DashPhase.Startup, "animation de test");
        // drapeau vert chronometre depuis son apparition
        var e2 = new DashEngine(s); var g = DF(0, 100); e2.Update(g); g = DF(100, 100); e2.Update(g);
        g = DF(200, 100); g.FlagGreen = true; o = e2.Update(g); var sides = e2.Layout.Sides; T.Ok(o.Colors[sides[0]] == "#00FF00", "vert au passage du drapeau");
        g = DF(210, 100); g.FlagGreen = true; o = e2.Update(g); T.Ok(o.Colors[sides[0]] == "#000000", "vert s'eteint apres 4 s meme s'il reste a 1");
        // changement de preset
        s.PresetName = "Sticks 5\" (4 + 6 + 4)"; e2.Rebuild(); g = DF(300, 100); o = e2.Update(g); T.Ok(o.Colors.Length == 14, "preset change : 14 LED");
    }

    static void AnyLedCountTests()
    {
        for (int top = 0; top <= 40; top += 1) for (int side = 0; side <= 3; side++)
        {
            var s = DS(); s.Custom = new LedPreset("x", false, new LedSegment(Side.Left, side), new LedSegment(Side.Top, top), new LedSegment(Side.Right, side)); s.PresetName = LedPresets.CustomName; s.Sanitize();
            var e = new DashEngine(s);
            int total = Math.Min(64, 2 * side + top);
            if (total == 0) { s.Custom = LedPresets.DefaultCustom(); }
            foreach (double rpm in new[] { 0.0, 6200, 7400, 7900, 8000 })
            {
                var f = DF(0.3, rpm); f.FlagYellow = rpm == 7400; f.PitLimiter = rpm == 6200; f.StartupElapsed = rpm == 0 ? 1.0 : -1;
                var o = DashEffects.Render(e.Layout, s, f);
                if (o.Colors.Length != e.Layout.Total || o.Colors.Any(c => c == null || c.Length != 7 || c[0] != '#')) { T.Ok(false, "dash " + top + "/" + side + " : sortie invalide"); }
            }
            if (total > 0 && e.Layout.Total != total) T.Ok(false, "nombre de LED " + top + "/" + side);
        }
        T.Ok(true, "N LED quelconque (0..64) : sorties valides");
    }

    static void JsonTests()
    {
                var d = DS(); d.PresetName = LedPresets.CustomName; d.ColorIdle = "#123456";
        var d2 = JsonConvert.DeserializeObject<DashSettings>(JsonConvert.SerializeObject(d)); d2.Sanitize(); T.Ok(d2.ColorIdle == "#123456" && d2.Custom.Total == d.Custom.Total, "reglages LED : aller-retour JSON");
        var d3 = JsonConvert.DeserializeObject<DashSettings>(JsonConvert.SerializeObject(DS())); d3.Sanitize(); var d4 = JsonConvert.DeserializeObject<DashSettings>(JsonConvert.SerializeObject(d3)); d4.Sanitize(); T.Ok(d4.Custom.Total == DS().Custom.Total, "relire / sauver 2 fois ne double pas les troncons");
        var bad = new DashSettings { ColorRed = "zzz", ShiftFullPct = 3, Brightness = 900, Custom = null }; bad.Sanitize(); T.Ok(bad.ColorRed == "#FF0000" && bad.ShiftFullPct > bad.ShiftStartPct && bad.Brightness == 100 && bad.Custom.Total > 0, "reglages LED invalides corriges");
        T.Ok(Rgb.Parse("#C1C107", Rgb.Black).ToHex() == "#C1C107" && !Rgb.TryParse("#12", out var _) && !Rgb.TryParse(null, out var _2), "couleurs");
    }

    // ============================================================ apercu : JSON des 3 situations pour le script PNG
    static void Preview(string path)
    {
        var s = DS(); var e = new DashEngine(s); var lay = e.Layout;
        var scenes = new List<object>();
        Action<string, DashFrame> add = (name, f) => { var o = DashEffects.Render(lay, s, f); scenes.Add(new { name, phase = o.Phase.ToString(), shift = o.ShiftPercent, active = o.Active, colors = o.Colors }); };
        var a = DF(0, 0); a.StartupElapsed = 0.18 * s.StartupSeconds; add("Demarrage (comete)", a);
        var b = DF(0.2, 0.95 * 8000); add("Shift a 95 %", b);
        var c = DF(0, 6000); c.FlagBlue = true; c.Time = 0.1; add("Drapeau bleu", c);
        File.WriteAllText(path, JsonConvert.SerializeObject(new { left = lay.Left, top = lay.Top, right = lay.Right, total = lay.Total, scenes }));
    }

    // ============================================================ LIGHTBOX
    static LB.LightBoxSettings LBS() { var s = new LB.LightBoxSettings(); s.Sanitize(); return s; }
    static LB.LightBoxInput LBI(string gear = "3", double rpm = 50) { return new LB.LightBoxInput { GameRunning = true, Gear = gear, RpmPct = rpm, Time = 0.01 }; }

    static void LightBoxTests()
    {
        var s = LBS();
        T.Ok(s.Mode == LB.LightBoxMode.SimHubDevice && s.Width == 16 && s.LedCount == 128, "LightBox : defauts = mode appareil SimHub, 16x8");
        // cablage : chaque combinaison donne une bijection (x,y) -> index
        bool allOk = true;
        foreach (int panels in new[] { 1, 2 }) foreach (int rot in new[] { 0, 90, 180, 270 }) foreach (bool serp in new[] { false, true }) foreach (bool swap in new[] { false, true }) foreach (bool mir in new[] { false, true })
                        {
                            var c = LBS(); c.Panels = panels; c.Rotation = rot; c.Serpentine = serp; c.SwapPanels = swap; c.MirrorX = mir; c.Sanitize();
                            var seen = new HashSet<int>();
                            for (int y = 0; y < 8; y++) for (int x = 0; x < c.Width; x++) { int i = LB.LightBoxLayout.Index(x, y, c); if (i < 0 || i >= c.LedCount || !seen.Add(i)) allOk = false; }
                            if (seen.Count != c.LedCount) allOk = false;
                        }
        T.Ok(allOk, "LightBox : chaque cablage (1-2 matrices, rotation, serpentin, inversion, miroir) = une LED par pixel");
        T.Ok(LB.LightBoxLayout.Index(0, 0, s) == 0 && LB.LightBoxLayout.Index(7, 0, s) == 7 && LB.LightBoxLayout.Index(0, 1, s) == 8 && LB.LightBoxLayout.Index(8, 0, s) == 64, "LightBox : cablage par defaut ligne par ligne, matrice droite = LED 64+");
        var sp = LBS(); sp.Serpentine = true; T.Ok(LB.LightBoxLayout.Index(0, 1, sp) == 15, "LightBox : serpentin, ligne 2 a l'envers");

        // scenes et priorites
        var f = LB.LightBoxRenderer.Render(LBI("3", 50), s);
        T.Ok(f.Scene == LB.LightBoxScene.Gear && f.ShiftLevel == 0 && f.LitCount > 5, "LightBox : rapport affiche, pas de shift a 50 %");
        T.Ok(LB.LightBoxRenderer.Render(new LB.LightBoxInput(), s).Scene == LB.LightBoxScene.Idle, "LightBox : jeu arrete = eteinte");
        var off = LBS(); off.Enabled = false; T.Ok(LB.LightBoxRenderer.Render(LBI(), off).LitCount == 0, "LightBox desactivee : rien d'allume");
        T.Ok(LB.LightBoxRenderer.ShiftLevel(79, s) == 0 && LB.LightBoxRenderer.ShiftLevel(80, s) == 1 && LB.LightBoxRenderer.ShiftLevel(94.9, s) == 7 && LB.LightBoxRenderer.ShiftLevel(95, s) == 8, "LightBox : shift lights 0 -> 8 entre 80 et 95 %");
        var red = LBI("5", 99); T.Ok(LB.LightBoxRenderer.Render(red, s).Scene == LB.LightBoxScene.Redline, "LightBox : zone rouge a 99 %");
        var fl = LBI(); fl.Yellow = true; var ff = LB.LightBoxRenderer.Render(fl, s);
        T.Ok(ff.Scene == LB.LightBoxScene.Flag && ff.Flag == "Jaune" && ff.LitCount == 128, "LightBox : drapeau jaune plein ecran");
        fl.Blue = true; T.Ok(LB.LightBoxRenderer.Render(fl, s).Flag == "Bleu", "LightBox : bleu prioritaire sur jaune");
        fl.Black = true; T.Ok(LB.LightBoxRenderer.Render(fl, s).Flag == "Noir", "LightBox : noir prioritaire");
        var pit = LBI(); pit.PitLimiter = true; pit.Yellow = true; T.Ok(LB.LightBoxRenderer.Render(pit, s).Scene == LB.LightBoxScene.PitLimiter, "LightBox : pit limiter prioritaire sur drapeau");
        var spot = LBI(); spot.SpotterLeft = true; spot.PitLimiter = true; var sf = LB.LightBoxRenderer.Render(spot, s);
        T.Ok(sf.Scene == LB.LightBoxScene.Spotter && sf.LitCount > 0, "LightBox : spotter prioritaire sur tout");
        bool leftOnly = true; for (int y = 0; y < 8; y++) for (int x = 8; x < 16; x++) if (!sf[x, y].IsOff) leftOnly = false;
        T.Ok(leftOnly, "LightBox : voiture a gauche dessinee sur la matrice de gauche seulement");
        var noSpot = LBS(); noSpot.ShowSpotter = false; T.Ok(LB.LightBoxRenderer.Render(spot, noSpot).Scene == LB.LightBoxScene.PitLimiter, "LightBox : spotter decoche = ignore");
        T.Ok(LB.LightBoxRenderer.GearChar("0") == 'N' && LB.LightBoxRenderer.GearChar("-1") == 'R' && LB.LightBoxRenderer.GearChar("7") == '7' && LB.LightBoxRenderer.GearChar("") == '-', "LightBox : rapports N / R / chiffres");

        // fil : luminosite + protocole
        var big = LBS(); big.MaxMilliamps = 10000;
        var w = LB.LightBoxLayout.ToWire(ff, big);
        T.Ok(w.Length == 384 && w[0] == (byte)Math.Round(255 * 0.40) && w[1] == (byte)Math.Round(208 * 0.40), "LightBox : image envoyee avec la luminosite (40 %)");
        var wl = LB.LightBoxLayout.ToWire(ff, s); double ma = 0; foreach (var b in wl) ma += b / 255.0 * 20;
        T.Ok(ma <= 501 && ma > 450, "LightBox : jaune plein ecran limite a 500 mA (" + Math.Round(ma) + " mA)");
        var fz = LBI(); fz.Blue = true; fz.Time = 0.2; T.Ok(LB.LightBoxRenderer.Render(fz, s).LitCount == 0, "LightBox : drapeau bleu completement eteint pendant le clignotement");
        var ab = LBI("4", 50); ab.AbsActive = true; T.Ok(LB.LightBoxRenderer.Render(ab, s).Scene == LB.LightBoxScene.Abs, "LightBox : ABS en action = A");
        var tcx = LBI("4", 50); tcx.TcActive = true; T.Ok(LB.LightBoxRenderer.Render(tcx, s).Scene == LB.LightBoxScene.Tc, "LightBox : antipatinage = T");
        var ys = LBI(); ys.Yellow = true; ys.YellowInMySector = false; T.Ok(LB.LightBoxRenderer.Render(ys, s).Scene == LB.LightBoxScene.Gear, "LightBox : jaune ailleurs sur la piste = pas de drapeau");
        ys.YellowInMySector = true; T.Ok(LB.LightBoxRenderer.Render(ys, s).Flag == "Jaune", "LightBox : jaune dans mon secteur = drapeau");
        var ya = LBS(); ya.YellowMySectorOnly = false; ys.YellowInMySector = false; T.Ok(LB.LightBoxRenderer.Render(ys, ya).Flag == "Jaune", "LightBox : option decochee = jaune partout");
        var fr = LB.LightBoxProtocol.EncodeFrame(w);
        int sum = 0; foreach (var b in w) sum += b;
        T.Ok(fr.Length == 389 && fr[0] == 0xA5 && fr[1] == 0x5A && fr[2] == 0 && fr[3] == 128 && fr[388] == (byte)sum, "LightBox : trame A5 5A + nombre + RGB + somme");
        int v, n; T.Ok(LB.LightBoxProtocol.TryParseHello("AVIXLIGHTBOX,1,128\r", out v, out n) && v == 1 && n == 128 && !LB.LightBoxProtocol.TryParseHello("AVIXWIND,2", out v, out n), "LightBox : poignee de main");
        var bad = new LB.LightBoxSettings { Brightness = 500, Panels = 7, Rotation = 100, ShiftStartPct = 99, ShiftPct = 10, RedlinePct = 5, Port = null }; bad.Sanitize();
        T.Ok(bad.Brightness == 100 && bad.Panels == 2 && bad.Rotation == 90 && bad.ShiftPct > bad.ShiftStartPct && bad.RedlinePct >= bad.ShiftPct && bad.Port == "", "LightBox : reglages hors bornes corriges");
        T.Ok(LB.Rgb.Parse("#C1C107", LB.Rgb.Off).Hex == "#C1C107" && LB.Rgb.Parse("zz", new LB.Rgb(1, 2, 3)).R == 1, "LightBox : couleurs hexa");
    }
}
