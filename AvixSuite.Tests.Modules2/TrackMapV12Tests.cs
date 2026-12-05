// Track Map (v1.2) : drapeau jaune local (zone / secteur / carte), temps au tour, classement alterne.
using System.Linq;
using Avix.TrackMap.Core;

static class TrackMapV12Tests
{
    static RaceSnapshot Snap(double t, double stoppedFrac, double moving)
    {
        var s = new RaceSnapshot { Valid = true, TimeMs = t, TrackLengthM = 5000, Frac = moving, SpeedKmh = 200, Lap = 3 };
        s.Cars.Add(new CarInfo { Id = "me", IsPlayer = true, Frac = moving, Class = "GT3" });
        s.Cars.Add(new CarInfo { Id = "crash", Frac = stoppedFrac, Class = "GT3" });
        for (int i = 0; i < 4; i++) s.Cars.Add(new CarInfo { Id = "c" + i, Frac = (moving + 0.1 * (i + 1)) % 1, Class = "HY" });
        return s;
    }

    public static void Run()
    {
        var cfg = new PluginSettings(); cfg.Sanitize();
        var map = new ClassMapper(cfg.ClassTable);
        T.Ok(cfg.YellowMode == (int)YellowMode.Zone && cfg.ShowLapTime && cfg.PosAltSeconds == 5, "defauts : jaune = zone, temps au tour affiche, alternance 5 s");

        var yd = new YellowDetector();
        FrameData f = null;
        // 200 km/h sur 5 km = 0,0111 tour/s ; la voiture « crash » reste a 0,40
        for (int k = 0; k <= 40; k++)
        {
            double t = k * 250, mv = (0.0111 * t / 1000) % 1;
            var s = Snap(t, 0.40, mv);
            for (int i = 2; i < s.Cars.Count; i++) s.Cars[i].Frac = (s.Cars[i].Frac + 0) % 1;
            f = FrameBuilder.Build(s, cfg, map, 21845, 43690, yd);
        }
        var crash = f.Cars.Where(c => (c.St & Proto.StYellow) != 0).ToArray();
        T.Ok(crash.Length == 1 && System.Math.Abs(crash[0].Frac - FrameBuilder.ToU16(0.40)) < 2, "voiture arretee en piste : marquee jaune (zone)");
        T.Ok(f.SectorYellow == 0 && (f.Flags & Proto.FlagYellowAll) == 0, "mode zone : ni secteur ni carte");

        cfg.YellowMode = (int)YellowMode.Sector;
        f = FrameBuilder.Build(Snap(10250, 0.40, 0.12), cfg, map, 21845, 43690, yd);
        T.Ok(f.SectorYellow == 2 && f.Cars.All(c => (c.St & Proto.StYellow) == 0), "mode secteur : secteur 2 (0,40) clignote");
        cfg.YellowMode = (int)YellowMode.WholeMap;
        f = FrameBuilder.Build(Snap(10500, 0.40, 0.12), cfg, map, 21845, 43690, yd);
        T.Ok((f.Flags & Proto.FlagYellowAll) != 0 && f.SectorYellow == 7, "mode carte : tout clignote");

        // tout le monde lent (formation) : pas de jaune
        var yd2 = new YellowDetector(); cfg.YellowMode = (int)YellowMode.Zone;
        for (int k = 0; k <= 40; k++)
        {
            var s = Snap(k * 250, 0.40, 0.2); s.SpeedKmh = 10;
            f = FrameBuilder.Build(s, cfg, map, 21845, 43690, yd2);
        }
        T.Ok(f.Cars.All(c => (c.St & Proto.StYellow) == 0), "tout le monde a l'arret : aucun jaune local");

        // temps au tour
        var sl = Snap(0, 0.4, 0.1); sl.LastLapMs = 102315; sl.BestLapMs = 102315;
        f = FrameBuilder.Build(sl, cfg, map, 21845, 43690);
        var pl = Wire.FramePayload(f); FrameData back;
        T.Ok(f.LastLapMs == 102315 && f.LapFlags == 1 && Wire.TryParseFrame(pl, out back) && back.LastLapMs == 102315 && back.LapFlags == 1, "temps au tour + meilleur tour : envoyes et relus");
        cfg.ShowLapTime = false;
        f = FrameBuilder.Build(sl, cfg, map, 21845, 43690);
        T.Ok(f.LastLapMs == 0 && Wire.FramePayload(f).Length == 12 + f.Cars.Length * 4, "option desactivee : trame d'origine");

        // classement alterne
        cfg.PosMode = (int)PosMode.Alternate; cfg.PosAltSeconds = 5;
        var a = FrameBuilder.Build(Snap(1000, 0.4, 0.1), cfg, map, 21845, 43690);
        var b = FrameBuilder.Build(Snap(6000, 0.4, 0.1), cfg, map, 21845, 43690);
        T.Ok(a.PosMode == 0 && b.PosMode == 1, "alterne : general 5 s puis categorie 5 s");
    }
}
