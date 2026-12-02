// Tests de la personnalisation LightBox (v1.2) : texte et vitesse hors course, dessin perso, ordre des scenes.
using System.Collections.Generic;
using System.Linq;
using Avix.LightBox.Core;
using Newtonsoft.Json;

static class LightBoxCustomTests
{
    static LightBoxSettings S() { var s = new LightBoxSettings(); s.Sanitize(); return s; }

    public static void Run()
    {
        var s = S();
        T.Ok(s.IdleText == "AVIX 3D" && s.IdleSpeed == 8 && s.IdleMode == LightBoxIdleMode.Text && s.Priority.SequenceEqual(LightBoxSettings.DefaultPriority), "defauts : AVIX 3D, 8 col/s, ordre d'origine");
        T.Ok(s.IdleImage.Length == 128 * 6 && s.IdleImage.All(ch => ch == '0'), "dessin vide = 128 LED eteintes");

        T.Ok(LightBoxRenderer.CleanText("Équipe #12 ok!") == "EQUIPE  12 OK!", "texte : accents retires, inconnus -> espace, majuscules");

        var idle = new LightBoxInput { GameRunning = false, Time = 0 };
        s.IdleText = "HELLO"; s.IdleSpeed = 0;
        var f = LightBoxRenderer.Render(idle, s);
        var f2 = LightBoxRenderer.Render(new LightBoxInput { GameRunning = false, Time = 5 }, s);
        T.Ok(f.Scene == LightBoxScene.Idle && f.LitCount > 0 && Enumerable.Range(0, f.Pixels.Length).All(i => f.Pixels[i].Equals(f2.Pixels[i])), "vitesse 0 : texte fixe");
        s.IdleSpeed = 20;
        var a = LightBoxRenderer.Render(new LightBoxInput { GameRunning = false, Time = 0 }, s);
        var b = LightBoxRenderer.Render(new LightBoxInput { GameRunning = false, Time = 0.1 }, s);
        T.Ok(Enumerable.Range(0, a.Pixels.Length).Any(i => !a.Pixels[i].Equals(b.Pixels[i])), "vitesse 20 : le texte defile");
        s.IdleText = "   "; T.Ok(LightBoxRenderer.Render(idle, s).LitCount == 0, "texte vide : rien");

        s = S(); s.IdleMode = LightBoxIdleMode.Image;
        s.SetImagePixel(0, 0, new Rgb(255, 0, 0)); s.SetImagePixel(15, 7, new Rgb(0, 0, 255)); s.SetImagePixel(99, 0, new Rgb(1, 1, 1));
        f = LightBoxRenderer.Render(idle, s);
        T.Ok(f.LitCount == 2 && f[0, 0].R == 255 && f[15, 7].B == 255, "dessin perso affiche tel quel");
        s.Panels = 1; s.Sanitize();
        T.Ok(LightBoxRenderer.Render(idle, s).LitCount == 1, "une seule matrice : 8 colonnes de gauche du dessin");
        s.Panels = 2; s.IdleImageBlink = true;
        var dim = LightBoxRenderer.Render(new LightBoxInput { GameRunning = false, Time = 1 }, s);
        T.Ok(dim[0, 0].R < 255 && dim[0, 0].R > 0, "dessin qui respire : attenue a mi-cycle");
        s.ShowIdle = false; T.Ok(LightBoxRenderer.Render(idle, s).LitCount == 0, "hors course : rien");
        T.Ok(LightBoxSettings.CleanImage("zz" + new string('F', 20)).Length == 768 && LightBoxSettings.CleanImage(null).Length == 768, "dessin abime : corrige");

        // ordre des scenes
        s = S();
        var both = new LightBoxInput { GameRunning = true, Time = 0, PitLimiter = true, SpotterLeft = true, Gear = "3" };
        T.Ok(LightBoxRenderer.Render(both, s).Scene == LightBoxScene.Spotter, "ordre d'origine : spotter avant pit limiter");
        s.Priority = new List<string> { "PitLimiter", "Spotter", "Flag", "Redline" };
        T.Ok(LightBoxRenderer.Render(both, s).Scene == LightBoxScene.PitLimiter, "ordre perso : pit limiter avant spotter");
        var redFlag = new LightBoxInput { GameRunning = true, Time = 0, Yellow = true, RpmPct = 100, Gear = "4" };
        s = S(); s.YellowMySectorOnly = false;
        T.Ok(LightBoxRenderer.Render(redFlag, s).Scene == LightBoxScene.Flag, "drapeau avant zone rouge (defaut)");
        s.Priority = new List<string> { "Redline", "Flag" }; s.Sanitize();
        T.Ok(s.Priority.Count == 4 && s.Priority[0] == "Redline" && LightBoxRenderer.Render(redFlag, s).Scene == LightBoxScene.Redline, "zone rouge en premier ; scenes manquantes rajoutees");
        var json = JsonConvert.DeserializeObject<LightBoxSettings>("{\"Priority\":[\"Flag\",\"Flag\",\"Bidon\",null]}"); json.Sanitize();
        T.Ok(json.Priority.Count == 4 && json.Priority.Distinct().Count() == 4, "JSON : doublons / inconnus / defauts reutilises -> 4 scenes uniques");
        var json2 = JsonConvert.DeserializeObject<LightBoxSettings>(JsonConvert.SerializeObject(json)); json2.Sanitize();
        T.Ok(json2.Priority.SequenceEqual(json.Priority), "ordre relu identique (pas de liste doublee)");
        var mine = S(); mine.Priority = new List<string> { "Redline", "PitLimiter", "Flag", "Spotter" };
        var back = JsonConvert.DeserializeObject<LightBoxSettings>(JsonConvert.SerializeObject(mine)); back.Sanitize();
        T.Ok(back.Priority.SequenceEqual(mine.Priority), "ordre perso enregistre puis relu a l'identique");
        var old = JsonConvert.DeserializeObject<LightBoxSettings>("{\"Enabled\":true}"); old.Sanitize();
        T.Ok(old.Priority.SequenceEqual(LightBoxSettings.DefaultPriority) && old.IdleText == "AVIX 3D", "reglages v1.1 : personnalisation par defaut");
    }
}
