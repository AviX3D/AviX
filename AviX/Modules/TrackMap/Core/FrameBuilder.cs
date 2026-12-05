using System;
using System.Collections.Generic;

namespace Avix.TrackMap.Core
{
    /// <summary>RaceSnapshot + reglages -> FRAME (SPEC 3.4) : classement, rival, plafond de 64 voitures, drapeaux.</summary>
    public static class FrameBuilder
    {
        sealed class Entry
        {
            public CarInfo Car; public double Frac; public bool Player, Pit, SameClass, Rival, Yellow;
            public string Cls; public byte Idx;
        }

        /// <summary>Remet une fraction de tour dans [0,1). NaN / infini / valeurs aberrantes (hors -1..2) : renvoie false.</summary>
        public static bool NormalizeFrac(double f, out double r)
        {
            r = 0;
            if (double.IsNaN(f) || double.IsInfinity(f) || f < -1.0 || f > 2.0) return false;
            r = f - Math.Floor(f);
            if (r >= 1.0) r = 0;
            return true;
        }

        public static ushort ToU16(double frac01) { return (ushort)Math.Max(0, Math.Min(65535, (int)Math.Round(frac01 * 65535.0))); }

        public static int SectorOf(double frac, int s1End, int s2End)
        {
            int f = ToU16(frac);
            return f < s1End ? 0 : (f < s2End ? 1 : 2);
        }

        static string Norm(string s) { return (s ?? "").Trim().TrimStart('#').Trim().ToUpperInvariant(); }
        static bool SameCls(string a, string b) { return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase); }

        /// <summary>Renvoie null si rien a envoyer (jeu arrete / menu / replay / position du pilote inconnue).</summary>
        public static FrameData Build(RaceSnapshot s, PluginSettings cfg, ClassMapper map, int s1End, int s2End, YellowDetector yellow = null)
        {
            if (s == null || !s.Valid || s.Suspended) return null;
            HashSet<string> yKeys = yellow != null ? yellow.Update(s) : null;
            double pf;
            if (!NormalizeFrac(s.Frac, out pf)) return null;

            // ---- liste des voitures valides
            var list = new List<Entry>();
            Entry player = null;
            int connectedTotal = 0;
            if (s.Cars != null)
            {
                foreach (var c in s.Cars)
                {
                    if (c == null || !c.Connected) continue;
                    connectedTotal++;
                    double f;
                    if (c.IsPlayer)
                    {
                        if (player != null) continue;
                        player = new Entry { Car = c, Frac = pf, Player = true, Pit = c.InPit || s.InPit, Cls = string.IsNullOrWhiteSpace(s.PlayerClass) ? c.Class : s.PlayerClass };
                        list.Add(player); continue;
                    }
                    if (!NormalizeFrac(c.Frac, out f)) continue;
                    list.Add(new Entry { Car = c, Frac = f, Pit = c.InPit, Cls = c.Class });
                }
            }
            if (player == null)
            {
                var pc = new CarInfo { Id = "player", Class = s.PlayerClass, Frac = pf, Position = s.Position, PositionInClass = s.PositionInClass, IsPlayer = true, InPit = s.InPit };
                player = new Entry { Car = pc, Frac = pf, Player = true, Pit = s.InPit, Cls = s.PlayerClass };
                list.Insert(0, player); connectedTotal++;
            }
            string pcls = player.Cls ?? "";
            int pos = s.Position > 0 ? s.Position : player.Car.Position;
            int posCls = s.PositionInClass > 0 ? s.PositionInClass : player.Car.PositionInClass;

            foreach (var e in list)
            {
                e.Yellow = yKeys != null && yKeys.Count > 0 && yKeys.Contains(e.Player ? "\u0001player" : YellowDetector.KeyOf(e.Car));
                e.Idx = map.Index(e.Cls);
                e.SameClass = e.Player || SameCls(e.Cls, pcls);
            }

            // ---- classement
            int sameCount = 0; foreach (var e in list) if (e.SameClass) sameCount++;
            bool cat = cfg.PosMode == (int)PosMode.Category
                || (cfg.PosMode == (int)PosMode.Alternate && ((long)Math.Floor(s.TimeMs / (Math.Max(2, cfg.PosAltSeconds) * 1000.0)) & 1) == 1);
            int position, total;
            if (!cat)
            {
                position = pos;
                // liste des adversaires disponible : on compte les voitures connectees ; sinon OpponentsCount (A VERIFIER : inclut-il le pilote ?)
                total = Math.Max(connectedTotal, s.OpponentsCount);
                if (list.Count > total) total = list.Count;
            }
            else
            {
                position = posCls;
                if (position <= 0 && pos > 0)
                {
                    // repli : rang parmi les voitures de la classe d'apres le classement general
                    int rank = 1; bool ok = true;
                    foreach (var e in list) if (e.SameClass && !e.Player) { if (e.Car.Position <= 0) { ok = false; break; } if (e.Car.Position < pos) rank++; }
                    position = ok ? rank : 0;
                }
                total = sameCount;
            }
            if (position < 0) position = 0;
            if (position > 0 && total < position) total = position;

            // ---- rival
            Entry rival = ChooseRival(list, player, cfg, pos, posCls);
            if (rival != null) rival.Rival = true;

            // ---- plafond 64 voitures : pilote + rival + les plus proches du pilote
            var chosen = new List<Entry>();
            chosen.Add(player);
            if (rival != null) chosen.Add(rival);
            foreach (var e in list) if (e.Yellow && e != player && e != rival && chosen.Count < 16) chosen.Add(e);   // voitures en cause d'un jaune : toujours envoyees
            var rest = new List<Entry>();
            foreach (var e in list) if (!chosen.Contains(e)) rest.Add(e);
            if (chosen.Count + rest.Count > Proto.MaxCars)
            {
                rest.Sort((a, b) => CircDist(a.Frac, pf).CompareTo(CircDist(b.Frac, pf)));
                rest = rest.GetRange(0, Proto.MaxCars - chosen.Count);
            }
            chosen.AddRange(rest);

            int ymode = cfg.YellowMode >= 0 ? cfg.YellowMode : (cfg.YellowAllSectors ? (int)YellowMode.WholeMap : (int)YellowMode.Sector);   // -1 : reglages non nettoyes (ancien comportement)
            if (s.YellowFlag && !player.Yellow) player.Yellow = true;   // le jeu signale un jaune la ou je suis
            var f2 = new FrameData();
            f2.Cars = new CarData[chosen.Count];
            for (int k = 0; k < chosen.Count; k++)
            {
                var e = chosen[k];
                int st = (e.Player ? Proto.StPlayer : 0) | (e.Rival ? Proto.StRival : 0) | (e.Pit ? Proto.StPit : 0) | (e.SameClass ? Proto.StSameClass : 0)
                       | (e.Yellow && ymode == (int)YellowMode.Zone ? Proto.StYellow : 0);
                f2.Cars[k] = new CarData(ToU16(e.Frac), e.Idx, st);
            }

            // ---- drapeaux
            int flags = Proto.FlagInSession;
            if (rival != null) flags |= Proto.FlagRival;
            if (s.BlueFlag) flags |= Proto.FlagBlue;
            if (player.Pit) flags |= Proto.FlagPlayerInPit;
            // Drapeau jaune : zone autour de l'incident (bit StYellow des voitures), secteur(s) concerne(s), ou toute la carte
            int sy = s.YellowSectorMask & 7;
            bool anyYellow = sy != 0;
            foreach (var e in list) if (e.Yellow) { anyYellow = true; if (ymode == (int)YellowMode.Sector) sy |= 1 << SectorOf(e.Frac, s1End, s2End); }
            if (ymode == (int)YellowMode.WholeMap && anyYellow) { flags |= Proto.FlagYellowAll; sy = 7; }
            if (ymode == (int)YellowMode.Zone && s.YellowSectorMask == 0) sy = 0;
            f2.Flags = (byte)flags;
            f2.SectorYellow = (byte)sy;
            f2.PosMode = (byte)(cat ? 1 : 0);
            f2.Position = (byte)Math.Min(255, position);
            f2.Total = (byte)Math.Min(255, total);
            f2.Label = cat ? (map.Label(pcls).Length > 0 ? map.Label(pcls) : "CLS") : "GEN";
            f2.Lap = (ushort)Math.Max(0, Math.Min(65535, s.Lap));
            if (cfg.ShowLapTime && s.LastLapMs > 0 && s.LastLapMs < 3600000)
            {
                f2.LastLapMs = (uint)Math.Round(s.LastLapMs);
                if (s.BestLapMs > 0 && Math.Abs(s.LastLapMs - s.BestLapMs) < 1) f2.LapFlags |= 1;
            }
            return f2;
        }

        static double CircDist(double a, double b) { double d = Math.Abs(a - b); return d > 0.5 ? 1 - d : d; }

        static Entry ChooseRival(List<Entry> list, Entry player, PluginSettings cfg, int pos, int posCls)
        {
            var mode = (RivalMode)cfg.RivalMode;
            if (mode == RivalMode.None) return null;
            if (mode == RivalMode.ByNumber)
            {
                string want = Norm(cfg.RivalNumber);
                if (want.Length == 0) return null;
                foreach (var e in list) if (!e.Player && Norm(e.Car.Number) == want) return e;
                return null;
            }
            bool ahead = mode == RivalMode.AheadInClass;
            var cands = new List<Entry>();
            foreach (var e in list) if (!e.Player && e.SameClass) cands.Add(e);
            if (cands.Count == 0) return null;

            Entry best = null; int bestKey = ahead ? int.MinValue : int.MaxValue;
            if (posCls > 0)
            {
                foreach (var e in cands)
                {
                    int k = e.Car.PositionInClass; if (k <= 0) continue;
                    if (ahead && k < posCls && k > bestKey) { best = e; bestKey = k; }
                    if (!ahead && k > posCls && k < bestKey) { best = e; bestKey = k; }
                }
                if (best != null) return best;
            }
            if (pos > 0)
            {
                bestKey = ahead ? int.MinValue : int.MaxValue;
                foreach (var e in cands)
                {
                    int k = e.Car.Position; if (k <= 0) continue;
                    if (ahead && k < pos && k > bestKey) { best = e; bestKey = k; }
                    if (!ahead && k > pos && k < bestKey) { best = e; bestKey = k; }
                }
                if (best != null) return best;
            }
            // repli : voiture de la classe la plus proche sur la piste (devant = distance en avant la plus courte)
            double bd = 2;
            foreach (var e in cands)
            {
                double d = ahead ? e.Frac - player.Frac : player.Frac - e.Frac;
                d -= Math.Floor(d);
                if (d <= 0 || d > 0.5) continue;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }
    }
}
