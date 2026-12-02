using System;
using System.Collections.Generic;
using System.Linq;
using Avix.TrackMap.Core;

namespace Avix.TrackMap.Tests
{
    static class FrameTests
    {
        static CarInfo Car(string id, string num, string cls, double frac, int pos, int posCls, bool player = false, bool pit = false)
        { return new CarInfo { Id = id, Number = num, Class = cls, Frac = frac, Position = pos, PositionInClass = posCls, IsPlayer = player, InPit = pit }; }

        static RaceSnapshot Snap(params CarInfo[] cars)
        {
            var s = new RaceSnapshot { Valid = true, Game = "G", Circuit = "C", Frac = 0.5, Lap = 7, PlayerClass = "GT3", LapValid = true };
            foreach (var c in cars) { s.Cars.Add(c); if (c.IsPlayer) { s.Frac = c.Frac; s.Position = c.Position; s.PositionInClass = c.PositionInClass; s.PlayerClass = c.Class; } }
            return s;
        }

        public static void Run()
        {
            var map = new ClassMapper(ClassMapper.DefaultTable());
            T.Section("Classes -> palette");
            Func<string, int> idx = c => map.Index(c);
            T.True(idx("Hypercar") == 0 && idx("LMH") == 0 && idx("LMDh") == 0 && idx("HYPERCAR") == 0 && idx("Hyper") == 0, "Hypercar / Hyper / LMH / LMDh -> 0 (insensible a la casse)");
            T.True(idx("LMP2") == 1 && idx("LMP2_ELMS") == 1 && idx("lmp2 pro-am") == 1, "LMP2 -> 1");
            T.True(idx("LMGT3") == 2 && idx("GT3") == 2 && idx("GT3 Pro") == 2 && idx("Porsche GT3 Cup") == 2, "LMGT3 / GT3 -> 2");
            T.True(idx("GTE") == 3 && idx("LMGTE Pro") == 3 && idx("GTE Am") == 3, "GTE -> 3");
            T.True(idx("GT4") == 4 && idx("GT4 European Series") == 4, "GT4 -> 4");
            T.True(idx("Formula 1") == 5 && idx("") == 5 && idx(null) == 5 && idx("   ") == 5 && idx("LMP3") == 5, "autres / vide / null -> 5");
            T.Eq("GT3", map.Label("LMGT3"), "libelle LMGT3 -> GT3");
            T.Eq("HYP", map.Label("Hypercar"), "libelle Hypercar -> HYP");
            T.Eq("LMP2", map.Label("LMP2"), "libelle LMP2 (4 caracteres)");
            T.Eq("PORS", map.Label("Porsche Cup"), "classe inconnue : 4 premiers caracteres majuscules");
            T.Eq("", map.Label(""), "classe vide : libelle vide");
            var custom = new List<ClassEntry> { new ClassEntry("formula", 6, "F1") }; custom.AddRange(ClassMapper.DefaultTable());
            var m2 = new ClassMapper(custom);
            T.True(m2.Index("Formula 1") == 6 && m2.Label("Formula 1") == "F1" && m2.Index("GT3") == 2, "table modifiable : une ligne ajoutee est prise en compte");
            var st = new PluginSettings { ClassTable = new List<ClassEntry> { new ClassEntry("zzz", 99, "toolongx"), null, new ClassEntry("  ", 1, "x") } }; st.Sanitize();
            T.True(st.ClassTable.Count == 1 && st.ClassTable[0].Index == 7 && st.ClassTable[0].Label == "TOOL", "reglages : index borne a 7, libelle a 4 car., lignes vides retirees");
            st = new PluginSettings { ClassTable = new List<ClassEntry>() }; st.Sanitize();
            T.True(st.ClassTable.Count == ClassMapper.DefaultTable().Count, "table vide -> table par defaut");

            var cfg = new PluginSettings();
            T.Section("Position general / categorie, libelle");
            {
                var cars = new List<CarInfo>();
                cars.Add(Car("me", "11", "GT3", 0.50, 14, 3, true));
                for (int i = 1; i <= 19; i++) cars.Add(Car("c" + i, (100 + i).ToString(), i % 2 == 0 ? "LMP2" : "GT3", i / 20.0, i < 14 ? i : i + 1, 0));
                // classement dans la classe : GT3 = me + impairs
                var s = Snap(cars.ToArray()); s.PositionInClass = 3;
                var f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(f.Position == 14 && f.Total == 20 && f.PosMode == 0 && f.Label == "GEN", "General : P14 / 20, libelle GEN");
                cfg.PosMode = 1;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                int gt3 = cars.Count(c => c.Class == "GT3");
                T.True(f.Position == 3 && f.Total == gt3 && f.PosMode == 1 && f.Label == "GT3", "Categorie : P3 / " + gt3 + " (voitures GT3), libelle GT3");
                T.True(f.Cars[0].St == (Proto.StPlayer | Proto.StSameClass) && f.Cars[0].Frac == FrameBuilder.ToU16(0.5) && f.Cars[0].Cls == 2, "le pilote est la premiere voiture : st = pilote + meme classe, classe 2");
                T.True(f.Cars.Count(c => (c.St & Proto.StSameClass) != 0) == gt3, "bit3 'meme classe' sur " + gt3 + " voitures");
                T.True(f.Lap == 7 && (f.Flags & Proto.FlagInSession) != 0, "tour 7, en session");
                // categorie sans PositionInClass : repli sur le rang parmi la classe d'apres le classement general
                s.PositionInClass = 0; foreach (var c in s.Cars) if (c.IsPlayer) c.PositionInClass = 0;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                int rank = 1 + cars.Count(c => !c.IsPlayer && c.Class == "GT3" && c.Position < 14);
                T.True(f.Position == rank, "Categorie sans PositionInClass : rang deduit du classement general (" + f.Position + " = " + rank + ")");
                cfg.PosMode = 0;
                s.Position = 0; foreach (var c in s.Cars) if (c.IsPlayer) c.Position = 0;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(f.Position == 0 && f.Total == 20, "position inconnue : 0 (le total reste affiche)");
                cfg.PosMode = 1; var sNoClass = Snap(Car("me", "1", "", 0.1, 1, 1, true)); sNoClass.PlayerClass = "";
                f = FrameBuilder.Build(sNoClass, cfg, map, 21845, 43690);
                T.True(f.Label == "CLS", "Categorie sans nom de classe : libelle CLS");
                cfg.PosMode = 0;
            }

            T.Section("Choix du rival");
            {
                var me = Car("me", "11", "GT3", 0.50, 10, 4, true);
                var ahead = Car("a", "51", "GT3", 0.53, 8, 3);
                var ahead2 = Car("a2", "52", "GT3", 0.60, 5, 1);
                var behind = Car("b", "77", "GT3", 0.47, 12, 5);
                var other = Car("o", "99", "LMP2", 0.51, 9, 3);       // autre classe, juste devant en general
                var s = Snap(me, ahead, ahead2, behind, other);
                cfg.RivalMode = (int)RivalMode.AheadInClass;
                var f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                Func<FrameData, string, CarData> rivalOf = (fr, _) => fr.Cars.FirstOrDefault(c => (c.St & Proto.StRival) != 0);
                var r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.53) && (f.Flags & Proto.FlagRival) != 0, "rival = voiture devant dans ma classe (P3 de la classe), pas la LMP2");
                T.True(f.Cars.Count(c => (c.St & Proto.StRival) != 0) == 1 && (r.St & Proto.StSameClass) != 0, "un seul rival, de ma classe");
                cfg.RivalMode = (int)RivalMode.BehindInClass;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690); r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.47), "rival = voiture derriere dans ma classe");
                cfg.RivalMode = (int)RivalMode.ByNumber; cfg.RivalNumber = "#99";
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690); r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.51) && r.Cls == 1, "rival par numero (#99) : peut etre d'une autre classe");
                cfg.RivalNumber = "404";
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(rivalOf(f, "") == null && (f.Flags & Proto.FlagRival) == 0, "numero introuvable : pas de rival, bit1 eteint");
                cfg.RivalNumber = "11";
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(rivalOf(f, "") == null, "le numero du pilote lui-meme n'est pas un rival");
                cfg.RivalMode = (int)RivalMode.None;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(rivalOf(f, "") == null, "aucun rival");
                // en tete de classe : pas de voiture devant
                cfg.RivalMode = (int)RivalMode.AheadInClass;
                var lead = Snap(Car("me", "11", "GT3", 0.5, 1, 1, true), Car("b", "77", "GT3", 0.47, 2, 2));
                f = FrameBuilder.Build(lead, cfg, map, 21845, 43690);
                T.True(rivalOf(f, "") == null, "leader de classe : pas de rival devant");
                // voiture devant deconnectee -> la suivante la plus proche en classement
                ahead.Connected = false;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690); r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.60), "voiture devant deconnectee : on prend la suivante au classement de la classe");
                ahead.Connected = true;
                // classements inconnus : repli sur la piste (voiture de ma classe la plus proche devant)
                foreach (var c in s.Cars) { c.Position = 0; c.PositionInClass = 0; }
                s.Position = 0; s.PositionInClass = 0;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690); r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.53), "sans classement : rival = voiture de ma classe la plus proche devant sur la piste");
                cfg.RivalMode = (int)RivalMode.BehindInClass;
                f = FrameBuilder.Build(s, cfg, map, 21845, 43690); r = rivalOf(f, "");
                T.True(r != null && r.Frac == FrameBuilder.ToU16(0.47), "sans classement : rival derriere = la plus proche derriere");
                cfg.RivalMode = (int)RivalMode.AheadInClass;
            }

            T.Section("Fractions hors bornes, voitures invalides, plafond de 64");
            {
                var me = Car("me", "1", "GT3", 0.5, 1, 1, true);
                var s = Snap(me, Car("n", "2", "GT3", double.NaN, 2, 2), Car("i", "3", "GT3", double.PositiveInfinity, 3, 3), Car("big", "4", "GT3", 1.0003, 4, 4),
                    Car("neg", "5", "GT3", -0.0002, 5, 5), Car("one", "6", "GT3", 1.0, 6, 6), Car("pct", "7", "GT3", 47.0, 7, 7), Car("neg2", "8", "GT3", -5, 8, 8));
                var gone = Car("x", "9", "GT3", 0.3, 9, 9); gone.Connected = false; s.Cars.Add(gone);
                var f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                var fr = f.Cars.Select(c => (int)c.Frac).OrderBy(x => x).ToList();
                T.True(f.Cars.Length == 4, "NaN, infini, 47.0 (pourcentage), -5 et voiture deconnectee ignores : 4 voitures restent (" + f.Cars.Length + ")");
                T.True(fr.Contains(FrameBuilder.ToU16(0.0003)) && fr.Contains(FrameBuilder.ToU16(0.9998)) && fr.Contains(0), "1.0003 -> 0.0003 ; -0.0002 -> 0.9998 ; 1.0 -> 0.0 (reboucle)");
                T.True(f.Total == 8, "total = voitures connectees (8) meme si certaines n'ont pas de position valide");
                // pilote sans position valide -> pas de frame
                var bad = Snap(me); bad.Frac = double.NaN;
                T.True(FrameBuilder.Build(bad, cfg, map, 1, 2) == null, "position du pilote NaN : pas de frame");
                var sus = Snap(me); sus.Suspended = true;
                T.True(FrameBuilder.Build(sus, cfg, map, 1, 2) == null && FrameBuilder.Build(new RaceSnapshot(), cfg, map, 1, 2) == null && FrameBuilder.Build(null, cfg, map, 1, 2) == null, "replay / menu / jeu arrete / null : pas de frame");
                // 100 voitures : on garde le pilote, le rival (meme loin) et les 62 plus proches
                var cars = new List<CarInfo> { Car("me", "1", "GT3", 0.50, 50, 20, true) };
                for (int i = 0; i < 99; i++) cars.Add(Car("c" + i, (200 + i).ToString(), "GT3", (i + 1) / 100.0 % 1.0, 0, 0));
                var rivalFar = cars[1 + 78]; rivalFar.PositionInClass = 19;      // rival tres loin sur la piste (frac 0.79)
                var s2 = Snap(cars.ToArray()); cfg.RivalMode = (int)RivalMode.AheadInClass;
                f = FrameBuilder.Build(s2, cfg, map, 21845, 43690);
                T.True(f.Cars.Length == 64, "100 voitures : plafonne a 64");
                T.True((f.Cars[0].St & Proto.StPlayer) != 0, "le pilote est toujours conserve (en premier)");
                T.True(f.Cars.Any(c => (c.St & Proto.StRival) != 0 && c.Frac == FrameBuilder.ToU16(rivalFar.Frac)), "le rival est conserve meme s'il est loin du pilote");
                double maxD = f.Cars.Skip(2).Max(c => { double d = Math.Abs(c.Frac / 65535.0 - 0.5); return d > 0.5 ? 1 - d : d; });
                double minOut = cars.Where(c => !c.IsPlayer && !f.Cars.Any(k => k.Frac == FrameBuilder.ToU16(c.Frac))).Select(c => { double d = Math.Abs(c.Frac - 0.5); return d > 0.5 ? 1 - d : d; }).Min();
                T.True(maxD <= minOut + 1e-4, "les 62 autres sont les plus proches du pilote (plus loin garde " + maxD.ToString("0.000") + " <= plus proche ecartee " + minOut.ToString("0.000") + ")");
                T.True(f.Total == 100, "le total affiche reste le vrai nombre de voitures (100)");
                var big = new List<CarInfo> { Car("me", "1", "GT3", 0.5, 1, 1, true) };
                for (int i = 0; i < 300; i++) big.Add(Car("z" + i, "n" + i, "GT3", (i % 100) / 100.0, 0, 0));
                T.True(FrameBuilder.Build(Snap(big.ToArray()), cfg, map, 1, 2).Total == 255, "total plafonne a 255 (u8)");
            }

            T.Section("Drapeaux, stands, secteurs");
            {
                var me = Car("me", "1", "GT3", 0.1, 1, 1, true);
                var s = Snap(me); s.YellowFlag = true; s.BlueFlag = true;
                var f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True((f.Flags & Proto.FlagBlue) != 0 && f.SectorYellow == 1 && (f.Flags & Proto.FlagYellowAll) == 0, "drapeau jaune : secteur 1 du pilote (frac 0.10) ; drapeau bleu allume");
                me.Frac = 0.5; s.Frac = 0.5; f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(f.SectorYellow == 2, "pilote a 0.50 : secteur 2 (bit1)");
                me.Frac = 0.9; s.Frac = 0.9; f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(f.SectorYellow == 4, "pilote a 0.90 : secteur 3 (bit2)");
                f = FrameBuilder.Build(s, cfg, map, 30000, 40000);
                T.True(f.SectorYellow == 4, "limites de secteurs du trace appris (30000 / 40000)");
                me.Frac = 30000 / 65535.0; s.Frac = me.Frac; f = FrameBuilder.Build(s, cfg, map, 30000, 40000);
                T.True(f.SectorYellow == 2, "exactement sur la limite s1End : appartient a S2 (S1 = [0, s1End[ )");
                cfg.YellowAllSectors = true; f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True((f.Flags & Proto.FlagYellowAll) != 0 && f.SectorYellow == 7, "option 'tous les secteurs' : bit3 + 7");
                cfg.YellowAllSectors = false;
                s.YellowFlag = false; s.BlueFlag = false; s.YellowSectorMask = 0b101; f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True(f.SectorYellow == 5 && f.Flags == Proto.FlagInSession, "masque de secteurs fourni par le jeu : repris tel quel, sans drapeau bleu");
                s.YellowSectorMask = 0; s.InPit = true; f = FrameBuilder.Build(s, cfg, map, 21845, 43690);
                T.True((f.Flags & Proto.FlagPlayerInPit) != 0 && (f.Cars[0].St & Proto.StPit) != 0, "pilote aux stands : bit4 de flags et bit2 de st");
                var other = Car("o", "2", "GT3", 0.6, 2, 2, false, true); var s2 = Snap(me, other);
                f = FrameBuilder.Build(s2, cfg, map, 21845, 43690);
                T.True(f.Cars.Count(c => (c.St & Proto.StPit) != 0) == 1, "voiture adverse aux stands : bit2 de st");
                // sans liste d'adversaires : le pilote seul, total tire de OpponentsCount
                var solo = new RaceSnapshot { Valid = true, Frac = 0.25, Position = 3, OpponentsCount = 12, PlayerClass = "GT3", Lap = 70000 };
                f = FrameBuilder.Build(solo, cfg, map, 21845, 43690);
                T.True(f.Cars.Length == 1 && f.Cars[0].Frac == FrameBuilder.ToU16(0.25) && f.Total == 12 && f.Position == 3 && f.Lap == 65535, "jeu sans liste d'adversaires : pilote seul, total = OpponentsCount, tour plafonne a 65535");
                solo.Position = 30; solo.OpponentsCount = 12; f = FrameBuilder.Build(solo, cfg, map, 21845, 43690);
                T.True(f.Total >= f.Position, "le total n'est jamais inferieur a la position");
            }
        }
    }
}
