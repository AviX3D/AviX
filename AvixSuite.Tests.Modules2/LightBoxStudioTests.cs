// Tests du studio LightBox (v1.3) : creations (dessins animes, textes avec valeurs du jeu, petite police), regles, apparence, fond, import.
using System;
using System.Collections.Generic;
using System.Linq;
using Avix.LightBox.Core;
using Newtonsoft.Json;

static class LightBoxStudioTests
{
    static LightBoxSettings S(int panels = 2) { var s = new LightBoxSettings { Panels = panels, Mode = LightBoxMode.AviXFirmware }; s.Sanitize(); return s; }
    static LightBoxInput Race(double t = 0) { return new LightBoxInput { GameRunning = true, Time = t, Gear = "3", Props = new Dictionary<string, object>() }; }

    static LbCreation Dot(string name, Rgb c, int x = 0, int y = 0)
    {
        var cr = new LbCreation { Name = name };
        cr.Sanitize(); cr.SetPixel(0, x, y, c);
        return cr;
    }

    public static void Run()
    {
        // ---- defauts / fichier
        var s = S();
        T.Ok(s.Creations.Count == 0 && s.Rules.Count == 0 && s.Skins.Count == 0 && s.Priority.SequenceEqual(LightBoxSettings.DefaultPriority), "studio : vide par defaut, ordre d'origine");
        var old = JsonConvert.DeserializeObject<LightBoxSettings>("{\"Enabled\":true,\"IdleText\":\"TOTO\"}"); old.Sanitize();
        T.Ok(old.Creations.Count == 0 && old.IdleText == "TOTO", "reglages v1.2 relus sans perte");

        // ---- petite police : toutes les lettres font bien 3 x 5
        var small = typeof(LightBoxRenderer).GetField("Small", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null) as Dictionary<char, string>;
        T.Ok(small.Values.All(v => v.Length == 15) && "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ".All(small.ContainsKey), "petite police : 36 caracteres de 3x5");

        // ---- dessin anime
        var anim = new LbCreation { Name = "Anim", Fps = 2, Frames = new List<string> { null, null, null } };
        anim.Sanitize();
        anim.SetPixel(0, 0, 0, new Rgb(255, 0, 0)); anim.SetPixel(1, 1, 0, new Rgb(0, 255, 0)); anim.SetPixel(2, 2, 0, new Rgb(0, 0, 255));
        s.Creations.Add(anim); s.IdleMode = LightBoxIdleMode.Creation; s.IdleCreationId = anim.Id; s.Sanitize();
        Func<double, LightBoxFrame> idle = t => LightBoxRenderer.Render(new LightBoxInput { GameRunning = false, Time = t }, s);
        T.Ok(idle(0)[0, 0].R == 255 && idle(0.6)[1, 0].G == 255 && idle(1.2)[2, 0].B == 255 && idle(1.6)[0, 0].R == 255, "animation : image 1, 2, 3 a 2 img/s puis boucle");
        anim.Loop = false;
        T.Ok(idle(10)[2, 0].B == 255 && idle(10).LitCount == 1, "animation sans boucle : reste sur la derniere image");
        T.Ok(idle(0).Scene == LightBoxScene.Idle && idle(0).Custom == "Anim", "hors course : creation choisie");

        // ---- texte : valeurs du jeu, couleurs, format
        var inp = Race();
        inp.Props["DataCorePlugin.GameData.Position"] = 3;
        inp.Props["DataCorePlugin.GameData.Fuel"] = 4.567;
        inp.Props["DataCorePlugin.GameData.BestLapTime"] = TimeSpan.FromSeconds(83.45);
        T.Ok(LightBoxRenderer.ExpandText("P{Position}", inp) == "P3", "texte : {Position} -> 3");
        T.Ok(LightBoxRenderer.ExpandText("{Essence}", inp) == "4.6" && LightBoxRenderer.ExpandText("{Essence:0.00}", inp) == "4.57" && LightBoxRenderer.ExpandText("{Essence:0}", inp) == "5", "texte : nombres et formats");
        T.Ok(LightBoxRenderer.ExpandText("{DataCorePlugin.GameData.BestLapTime}", inp) == "1:23.4", "texte : temps au tour m:ss.f");
        T.Ok(LightBoxRenderer.ExpandText("{#FF0000}A{#00FF00}B", inp) == "AB" && LightBoxRenderer.ExpandText("{Inconnu.Truc}", inp) == "--", "texte : couleurs invisibles, propriete absente = --");
        var txt = new LbCreation { Name = "Pos", Kind = LbKind.Text, Text = "{#FF0000}P{#00FF00}{Position}", SmallFont = true };
        txt.Sanitize();
        var one = S(1);
        var tf = LightBoxRenderer.RenderCreation(txt, inp, one, 0);
        bool red = false, green = false;
        for (int x = 0; x < 3; x++) for (int y = 0; y < 8; y++) red |= tf[x, y].R == 255 && tf[x, y].G == 0;
        for (int x = 4; x < 8; x++) for (int y = 0; y < 8; y++) green |= tf[x, y].G == 255 && tf[x, y].R == 0;
        T.Ok(tf.Width == 8 && red && green, "petite police : « P3 » tient sur une matrice 8x8, P rouge, 3 vert");
        txt.SmallFont = false; txt.TextSpeed = 10; txt.Text = "HELLO";
        var a = LightBoxRenderer.RenderCreation(txt, Race(0), one, 0); var b = LightBoxRenderer.RenderCreation(txt, Race(0.35), one, 0);
        T.Ok(Enumerable.Range(0, a.Pixels.Length).Any(i => !a.Pixels[i].Equals(b.Pixels[i])), "texte qui defile");

        // ---- conditions
        T.Ok(LbProps.Test(4.5, LbOp.Less, "5") && !LbProps.Test(5.5, LbOp.Less, "5") && LbProps.Test("4,5", LbOp.Less, "5"), "condition : plus petit que (virgule acceptee)");
        T.Ok(LbProps.Test(true, LbOp.IsTrue, "") && LbProps.Test(0, LbOp.IsFalse, "") && LbProps.Test("Porsche 963", LbOp.Contains, "963") && LbProps.Test("ACC", LbOp.Equal, "acc"), "condition : vrai / faux / contient / egal (texte)");
        T.Ok(!LbProps.Test(null, LbOp.Greater, "1") && !LbProps.Test("abc", LbOp.Less, "5") && LbProps.Test(TimeSpan.FromSeconds(90), LbOp.Greater, "60"), "condition : valeur absente / texte = faux ; temps en secondes");

        // ---- regles : plein ecran dans l'ordre de priorite
        s = S();
        var low = Dot("LOW", new Rgb(255, 0, 0), 5, 5); s.Creations.Add(low);
        var rule = new LbRule { Name = "Essence basse", Property = "Essence", Op = LbOp.Less, Value = "5", CreationId = low.Id };
        s.Rules.Add(rule); s.Sanitize();
        T.Ok(s.Priority[0] == LbRule.Key(rule.Id) && s.Priority.Count == 5, "nouvelle regle : en tete de l'ordre");
        T.Ok(LbProps.Needed(s).Contains("DataCorePlugin.GameData.Fuel"), "raccourci Essence -> propriete SimHub lue");
        var r1 = Race(); r1.Props["DataCorePlugin.GameData.Fuel"] = 3.0;
        var f = LightBoxRenderer.Render(r1, s);
        T.Ok(f.Scene == LightBoxScene.Custom && f.Custom == "Essence basse" && f[5, 5].R == 255 && f.LitCount == 1, "regle vraie : creation en plein ecran");
        r1.Props["DataCorePlugin.GameData.Fuel"] = 30.0;
        T.Ok(LightBoxRenderer.Render(r1, s).Scene == LightBoxScene.Gear, "regle fausse : rapport");
        r1.Props["DataCorePlugin.GameData.Fuel"] = 3.0; r1.PitLimiter = true;
        T.Ok(LightBoxRenderer.Render(r1, s).Scene == LightBoxScene.Custom, "regle avant le pit limiter (en tete)");
        s.Priority.Remove(LbRule.Key(rule.Id)); s.Priority.Add(LbRule.Key(rule.Id)); s.Sanitize();
        T.Ok(LightBoxRenderer.Render(r1, s).Scene == LightBoxScene.PitLimiter, "regle deplacee en dernier : pit limiter d'abord");
        rule.Enabled = false; r1.PitLimiter = false;
        T.Ok(LightBoxRenderer.Render(r1, s).Scene == LightBoxScene.Gear, "regle desactivee : ignoree");
        rule.Enabled = true;
        var idleIn = new LightBoxInput { GameRunning = false, Props = r1.Props };
        T.Ok(LightBoxRenderer.Render(idleIn, s).Scene == LightBoxScene.Custom, "regle aussi hors course");
        rule.AlsoIdle = false;
        T.Ok(LightBoxRenderer.Render(idleIn, s).Scene == LightBoxScene.Idle, "regle en course seulement");

        // ---- regle par-dessus + bouton
        s = S();
        var star = Dot("Etoile", new Rgb(0, 0, 255), 0, 0); s.Creations.Add(star);
        var over = new LbRule { Name = "Bouton", Trigger = LbTrigger.Button, Button = 2, CreationId = star.Id, Overlay = true };
        s.Rules.Add(over); s.Sanitize();
        var r2 = Race(); r2.RpmPct = 10;
        T.Ok(LightBoxRenderer.Render(r2, s)[0, 0].IsOff, "bouton non appuye : rien");
        r2.Slots = new bool[9]; r2.Slots[2] = true; r2.SlotSince = new double[9];
        var fo = LightBoxRenderer.Render(r2, s);
        T.Ok(fo.Scene == LightBoxScene.Gear && fo[0, 0].B == 255 && fo.LitCount > 1, "par-dessus : etoile + rapport visibles");
        double st;
        T.Ok(LightBoxRenderer.RuleActive(new LbRule { Trigger = LbTrigger.Always }, r2, out st), "toujours : active");

        // ---- apparence des scenes + fond
        s = S();
        var pit = Dot("MonPit", new Rgb(0, 255, 0), 3, 3); s.Creations.Add(pit);
        var bg = Dot("Fond", new Rgb(200, 200, 200), 0, 7); s.Creations.Add(bg);
        s.Skins = new Dictionary<string, string> { { "PitLimiter", pit.Id }, { "Bidon", pit.Id }, { "Flag:Jaune", "inexistant" } };
        s.BackgroundCreationId = bg.Id; s.BackgroundDim = 50; s.Sanitize();
        T.Ok(s.Skins.Count == 1, "apparences : cles inconnues / creations absentes retirees");
        var r3 = Race(); r3.PitLimiter = true;
        var fp = LightBoxRenderer.Render(r3, s);
        T.Ok(fp.Scene == LightBoxScene.PitLimiter && fp[3, 3].G == 255 && fp.LitCount == 1, "pit limiter : ma creation a la place des chevrons");
        r3.PitLimiter = false;
        var fg = LightBoxRenderer.Render(r3, s);
        T.Ok(fg.Scene == LightBoxScene.Gear && fg[0, 7].R == 100 && fg.LitCount > 1, "fond attenue (50 %) derriere le rapport");

        // ---- suppression d'une creation : references nettoyees
        s.Creations.Remove(pit); s.Sanitize();
        T.Ok(s.Skins.Count == 0, "creation supprimee : apparence revient a l'origine");
        s.Creations.Clear(); s.Sanitize();
        T.Ok(s.BackgroundCreationId == "", "creation supprimee : fond retire");

        // ---- JSON : aller-retour sans doublons
        s = S(); s.Creations.Add(anim.Clone()); s.Rules.Add(new LbRule { CreationId = anim.Id }); s.Sanitize();
        var back = JsonConvert.DeserializeObject<LightBoxSettings>(JsonConvert.SerializeObject(s)); back.Sanitize();
        T.Ok(back.Creations.Count == 1 && back.Creations[0].Frames.Count == 3 && back.Rules.Count == 1 && back.Rules[0].CreationId == anim.Id && back.Priority.Count == 5, "JSON : creations / regles / ordre relus a l'identique");
        var junk = JsonConvert.DeserializeObject<LightBoxSettings>("{\"Creations\":[null,{\"Id\":\"a\",\"Frames\":[\"zz\"],\"Fps\":999},{\"Id\":\"a\"}],\"Rules\":[{\"Op\":99,\"Button\":42,\"CreationId\":\"x\"}]}"); junk.Sanitize();
        T.Ok(junk.Creations.Count == 2 && junk.Creations[0].Id != junk.Creations[1].Id && junk.Creations[0].Fps == 30 && junk.Creations[0].Frames[0].Length == 768
             && junk.Rules[0].Button == 8 && junk.Rules[0].CreationId == "" && junk.Rules[0].Op == LbOp.Greater, "fichier abime : corrige (ids uniques, bornes)");

        // ---- outils d'image
        var ramp = new byte[4 * 4 * 4];
        for (int i = 0; i < 16; i++) { ramp[i * 4 + 2] = 255; ramp[i * 4 + 3] = 255; }      // image 4x4 rouge opaque
        var px = LbImage.Downscale(ramp, 4, 4, 8, 8, true, 12);
        T.Ok(px.All(p => p.R == 255 && p.G == 0), "import : image agrandie / reduite, couleur gardee");
        var wide = new byte[16 * 4 * 4];
        for (int i = 0; i < 64; i++) { wide[i * 4 + 1] = 255; wide[i * 4 + 3] = 255; }      // 16x4 verte
        var fit = LbImage.Downscale(wide, 16, 4, 8, 8, false, 12);
        T.Ok(fit[0].IsOff && fit[3 * 8 + 4].G == 255 && fit[7 * 8].IsOff, "import image entiere : bandes noires en haut et en bas");
        var tr = new byte[4 * 4 * 4];                                                        // transparent = eteint
        T.Ok(LbImage.Downscale(tr, 4, 4, 8, 8, true, 12).All(p => p.IsOff), "import : transparent = LED eteinte");
        var one1 = new LbCreation(); one1.Sanitize(); one1.SetPixel(0, 0, 0, new Rgb(9, 9, 9));
        string sh = LbImage.Shift(one1.Frames[0], -1, 0, 8);
        var chk = new LbCreation { Frames = new List<string> { sh } };
        T.Ok(chk.Pixel(0, 7, 0).R == 9 && chk.Pixel(0, 0, 0).IsOff, "decaler a gauche : boucle sur 8 colonnes");
        var m = new LbCreation { Frames = new List<string> { LbImage.Mirror(one1.Frames[0], true, 16) } };
        T.Ok(m.Pixel(0, 15, 0).R == 9, "miroir gauche / droite");
        var fl = new LbCreation { Frames = new List<string> { LbImage.Fill(LightBoxSettings.CleanImage(null), 3, 3, new Rgb(1, 2, 3), 8) } };
        T.Ok(fl.Pixel(0, 0, 0).B == 3 && fl.Pixel(0, 7, 7).B == 3 && fl.Pixel(0, 8, 0).IsOff, "pot de peinture : remplit la zone visible seulement");
    }
}
