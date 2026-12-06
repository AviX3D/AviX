// Onglet LightBox - Studio (v1.3) : mes creations (dessins animes, images / GIF importes, textes avec valeurs du jeu),
// scenes perso (regles), apparence des scenes d'origine, fond en course.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Avix.Modules2;
using Avix.Wind;
using Avix.LightBox.Core;
using Newtonsoft.Json;

namespace Avix.LightBox
{
    public partial class LightBoxSettingsView
    {
        enum Tool { Brush, Eraser, Fill, Picker }

        const double Cell = 26;
        LbCreation _cur;                 // creation en cours d'edition
        int _frame;                      // image en cours
        Tool _tool = Tool.Brush;
        bool _onion = true;              // pelure d'oignon : image precedente en transparence
        bool _busy;                      // remplissage des listes en cours (ignorer SelectionChanged)
        ComboBox _crList;
        TextBox _crName;
        StackPanel _drawPanel, _textPanel, _editor;
        Canvas _grid;
        Border[] _gridCells = new Border[0];
        int _gridW;
        TextBlock _frameLabel, _textNow;
        readonly List<Button> _toolBtns = new List<Button>();
        Canvas _mini;
        Border[] _miniDots = new Border[0];
        int _miniW;
        readonly double _miniStart = 0;
        readonly List<Action> _comboRefreshers = new List<Action>();
        readonly List<Action> _ruleRefreshers = new List<Action>();   // valeurs actuelles des proprietes (timer)
        StackPanel _rulesBox;
        Action _fillPriority;
        Action _refreshEditor;

        // ============================================================================ mes creations
        void BuildStudio(StackPanel page, LightBoxSettings s, Action save)
        {
            _refreshEditor = () => RefreshEditor(s);
            var st = Kit.Section(page, "Studio : mes créations");
            st.Children.Add(Kit.Hint("Crée ce que tu veux pour la LightBox : dessins image par image (animations), images ou GIF importés, textes avec les valeurs du jeu (position, tour, essence…). " +
                "Ensuite, utilise-les dans « Scènes perso », pour remplacer l'apparence d'une scène, en fond derrière le rapport ou hors course. Visible en mode Firmware AviX."));

            _crList = new ComboBox { Width = 260 };
            _crList.SelectionChanged += (o, e) =>
            {
                if (_busy || _crList.SelectedIndex < 0 || _crList.SelectedIndex >= s.Creations.Count) return;
                Select(s.Creations[_crList.SelectedIndex]);
            };
            st.Children.Add(Kit.Row("Création", _crList));
            var add = new WrapPanel();
            add.Children.Add(Kit.Btn("+ Dessin / animation", () => AddCreation(s, save, new LbCreation { Name = "Dessin " + (s.Creations.Count + 1), Kind = LbKind.Drawing })));
            add.Children.Add(Kit.Btn("+ Texte", () => AddCreation(s, save, new LbCreation { Name = "Texte " + (s.Creations.Count + 1), Kind = LbKind.Text, Text = "P{Position}", SmallFont = s.Width <= 8 })));
            add.Children.Add(Kit.Btn("Importer une image / un GIF…", () => ImportImage(s, save)));
            add.Children.Add(Kit.Btn("Dupliquer", () => { if (_cur == null) return; var c = _cur.Clone(); c.Id = ""; c.Name = (_cur.Name + " (copie)"); AddCreation(s, save, c); }));
            add.Children.Add(Kit.Btn("Supprimer", () =>
            {
                if (_cur == null) return;
                if (MessageBox.Show("Supprimer « " + _cur.Name + " » ? Les scènes qui l'utilisent n'afficheront plus rien.", "AVIX LightBox", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                s.Creations.Remove(_cur); _cur = null; save(); RefreshCreations(s); RefreshRules(s, save);
            }));
            st.Children.Add(add);
            var share = new WrapPanel();
            share.Children.Add(Kit.Btn("Exporter la création…", () => ExportCreation()));
            share.Children.Add(Kit.Btn("Importer une création (.avixlb)…", () => ImportCreation(s, save)));
            share.Children.Add(Kit.Btn("▶ Voir sur la LightBox (10 s)", () => { if (_cur != null) { s.Sanitize(); _m.PreviewCreation(_cur, 10); } }));
            st.Children.Add(share);

            _editor = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _crName = Kit.Str(() => _cur == null ? "" : _cur.Name, v => { if (_cur != null) _cur.Name = v; }, () => { save(); RefreshCreations(s); }, 220);
            _editor.Children.Add(Kit.Row("Nom", _crName));
            _mini = new Canvas();
            _editor.Children.Add(Kit.Row("Aperçu animé", new Border { Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), Padding = new Thickness(6), CornerRadius = new CornerRadius(6), Child = _mini }));

            BuildDrawPanel(s, save);
            BuildTextPanel(s, save);
            _editor.Children.Add(_drawPanel);
            _editor.Children.Add(_textPanel);
            st.Children.Add(_editor);

            RefreshCreations(s);
        }

        void AddCreation(LightBoxSettings s, Action save, LbCreation c)
        {
            c.Sanitize();
            s.Creations.Add(c);
            save();
            _cur = s.FindCreation(c.Id) ?? c;
            _frame = 0;
            RefreshCreations(s);
        }

        void Select(LbCreation c)
        {
            _cur = c; _frame = 0;
            if (_refreshEditor != null) _refreshEditor();
        }

        /// <summary>Recharge la liste des creations et toutes les listes deroulantes qui les proposent.</summary>
        void RefreshCreations(LightBoxSettings s)
        {
            _busy = true;
            try
            {
                _crList.Items.Clear();
                foreach (var c in s.Creations) _crList.Items.Add((c.Kind == LbKind.Text ? "Aa  " : "▦  ") + c.Name);
                if (_cur != null && !s.Creations.Contains(_cur)) _cur = s.FindCreation(_cur.Id);
                if (_cur == null && s.Creations.Count > 0) _cur = s.Creations[0];
                _crList.SelectedIndex = _cur == null ? -1 : s.Creations.IndexOf(_cur);
                foreach (var r in _comboRefreshers) r();
            }
            finally { _busy = false; }
            if (_refreshEditor != null) _refreshEditor();
        }

        // ---------------------------------------------------------------- editeur de dessin (image par image)
        void BuildDrawPanel(LightBoxSettings s, Action save)
        {
            _drawPanel = new StackPanel();
            var tools = new WrapPanel();
            foreach (var t in new[] { Tool.Brush, Tool.Eraser, Tool.Fill, Tool.Picker })
            {
                var tt = t;
                var b = Kit.Btn(t == Tool.Brush ? "✎ Pinceau" : t == Tool.Eraser ? "⌫ Gomme" : t == Tool.Fill ? "◩ Pot de peinture" : "◉ Pipette", () => { _tool = tt; ShowTools(); });
                b.Tag = tt; _toolBtns.Add(b); tools.Children.Add(b);
            }
            _drawPanel.Children.Add(tools);
            _drawPanel.Children.Add(Kit.Hint("Clic gauche (ou glisser) : outil choisi. Clic droit : gomme. La pipette prend la couleur d'une LED."));

            _grid = new Canvas { Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), Cursor = System.Windows.Input.Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left };
            bool painting = false, erasing = false;
            Action<System.Windows.Input.MouseEventArgs, bool> act = (e, first) =>
            {
                if (_cur == null || _cur.Kind != LbKind.Drawing) return;
                var p = e.GetPosition(_grid);
                int px = (int)(p.X / Cell), py = (int)(p.Y / Cell);
                if (px < 0 || px >= s.Width || py < 0 || py >= 8) return;
                if (erasing || _tool == Tool.Eraser) _cur.SetPixel(_frame, px, py, Rgb.Off);
                else if (_tool == Tool.Brush) _cur.SetPixel(_frame, px, py, Rgb.Parse(_pen, Rgb.Off));
                else if (_tool == Tool.Fill && first) _cur.Frames[_frame] = LbImage.Fill(_cur.Frames[_frame], px, py, Rgb.Parse(_pen, Rgb.Off), s.Width);
                else if (_tool == Tool.Picker && first) { var c = _cur.Pixel(_frame, px, py); if (!c.IsOff) { _pen = c.Hex; ShowPen(); } }
                PaintGrid(s);
            };
            _grid.MouseLeftButtonDown += (o, e) => { painting = true; erasing = false; _grid.CaptureMouse(); act(e, true); e.Handled = true; };
            _grid.MouseRightButtonDown += (o, e) => { painting = true; erasing = true; _grid.CaptureMouse(); act(e, true); e.Handled = true; };
            _grid.MouseMove += (o, e) => { if (painting && (erasing || _tool == Tool.Brush || _tool == Tool.Eraser)) act(e, false); };
            System.Windows.Input.MouseButtonEventHandler up = (o, e) => { if (!painting) return; painting = false; _grid.ReleaseMouseCapture(); save(); };
            _grid.MouseLeftButtonUp += up; _grid.MouseRightButtonUp += up;
            _drawPanel.Children.Add(new Border { Padding = new Thickness(6), Background = Kit.B(Color.FromRgb(0x08, 0x08, 0x08)), CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Child = _grid, Margin = new Thickness(0, 4, 0, 6) });

            // couleurs
            var pal = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            foreach (var hex in new[] { "#C1C107", "#FFFFFF", "#808080", "#FF2020", "#FF8C00", "#FFD000", "#00DC3C", "#00FFA0", "#00C8FF", "#2060FF", "#A040FF", "#FF40A0", "#8B4513" })
            {
                string h = hex; var c = Rgb.Parse(h, Rgb.Off);
                var sw = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = h };
                sw.MouseLeftButtonDown += (o, e) => { _pen = h; ShowPen(); if (_tool == Tool.Eraser || _tool == Tool.Picker) { _tool = Tool.Brush; ShowTools(); } };
                pal.Children.Add(sw);
            }
            _drawPanel.Children.Add(pal);
            _drawPanel.Children.Add(Kit.Row("Couleur (n'importe laquelle, #RRGGBB)", PenRow()));

            // images de l'animation
            _frameLabel = Kit.Text("");
            var nav = new StackPanel { Orientation = Orientation.Horizontal };
            var prev = Kit.Btn("◀", () => { if (_cur == null) return; _frame = (_frame - 1 + _cur.Frames.Count) % _cur.Frames.Count; PaintGrid(s); });
            var next = Kit.Btn("▶", () => { if (_cur == null) return; _frame = (_frame + 1) % _cur.Frames.Count; PaintGrid(s); });
            _frameLabel.Margin = new Thickness(4, 8, 12, 0);
            nav.Children.Add(prev); nav.Children.Add(_frameLabel); nav.Children.Add(next);
            _drawPanel.Children.Add(Kit.Row("Image de l'animation", nav));
            var fr = new WrapPanel();
            fr.Children.Add(Kit.Btn("+ Image vide", () => FrameOp(s, save, () => { _cur.Frames.Insert(_frame + 1, LightBoxSettings.CleanImage(null)); _frame++; })));
            fr.Children.Add(Kit.Btn("+ Copie de cette image", () => FrameOp(s, save, () => { _cur.Frames.Insert(_frame + 1, _cur.Frames[_frame]); _frame++; })));
            fr.Children.Add(Kit.Btn("Supprimer l'image", () => FrameOp(s, save, () => { if (_cur.Frames.Count > 1) { _cur.Frames.RemoveAt(_frame); _frame = Math.Min(_frame, _cur.Frames.Count - 1); } })));
            fr.Children.Add(Kit.Btn("⇠ Avancer", () => FrameOp(s, save, () => { if (_frame > 0) { var t = _cur.Frames[_frame]; _cur.Frames[_frame] = _cur.Frames[_frame - 1]; _cur.Frames[_frame - 1] = t; _frame--; } })));
            fr.Children.Add(Kit.Btn("Reculer ⇢", () => FrameOp(s, save, () => { if (_frame < _cur.Frames.Count - 1) { var t = _cur.Frames[_frame]; _cur.Frames[_frame] = _cur.Frames[_frame + 1]; _cur.Frames[_frame + 1] = t; _frame++; } })));
            _drawPanel.Children.Add(fr);
            var ed = new WrapPanel();
            ed.Children.Add(Kit.Btn("Effacer", () => FrameOp(s, save, () => _cur.Frames[_frame] = LightBoxSettings.CleanImage(null))));
            ed.Children.Add(Kit.Btn("Tout remplir", () => FrameOp(s, save, () => { var c = Rgb.Parse(_pen, Rgb.Off); for (int y = 0; y < 8; y++) for (int x = 0; x < s.Width; x++) _cur.SetPixel(_frame, x, y, c); })));
            ed.Children.Add(Kit.Btn("←", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Shift(_cur.Frames[_frame], -1, 0, s.Width))));
            ed.Children.Add(Kit.Btn("→", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Shift(_cur.Frames[_frame], 1, 0, s.Width))));
            ed.Children.Add(Kit.Btn("↑", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Shift(_cur.Frames[_frame], 0, -1, s.Width))));
            ed.Children.Add(Kit.Btn("↓", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Shift(_cur.Frames[_frame], 0, 1, s.Width))));
            ed.Children.Add(Kit.Btn("Miroir ↔", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Mirror(_cur.Frames[_frame], true, s.Width))));
            ed.Children.Add(Kit.Btn("Miroir ↕", () => FrameOp(s, save, () => _cur.Frames[_frame] = LbImage.Mirror(_cur.Frames[_frame], false, s.Width))));
            _drawPanel.Children.Add(ed);
            _drawPanel.Children.Add(Kit.Check("Pelure d'oignon (voir l'image précédente en transparence)", _onion, v => { _onion = v; PaintGrid(s); }));
            _drawPanel.Children.Add(_boundDraw);
            _drawPanel.Children.Add(Kit.Hint("Les LED éteintes sont transparentes : une création affichée « par-dessus » ou en fond laisse voir ce qu'il y a dessous."));
            ShowTools();
        }

        StackPanel PenRow()
        {
            var penSwatch = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(3), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var tb = Kit.Str(() => _pen, v => { var c = Rgb.Parse(v, new Rgb(1, 1, 1)); if (!(c.R == 1 && c.G == 1 && c.B == 1)) _pen = c.Hex; }, ShowPen, 90);
            _penBoxes.Add(tb); _penSwatches.Add(penSwatch);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(tb); row.Children.Add(penSwatch);
            return row;
        }

        void FrameOp(LightBoxSettings s, Action save, Action op)
        {
            if (_cur == null || _cur.Kind != LbKind.Drawing) return;
            op();
            if (_cur.Frames.Count > LbCreation.MaxFrames) { _cur.Frames.RemoveAt(_cur.Frames.Count - 1); _frame = Math.Min(_frame, _cur.Frames.Count - 1); }
            save();
            PaintGrid(s);
        }

        void ShowTools()
        {
            foreach (var b in _toolBtns) b.Opacity = (Tool)b.Tag == _tool ? 1.0 : 0.55;
        }

        void PaintGrid(LightBoxSettings s)
        {
            if (_cur == null || _cur.Kind != LbKind.Drawing) return;
            int w = s.Width;
            if (_gridW != w || _gridCells.Length != w * 8)
            {
                _grid.Children.Clear();
                _grid.Width = w * Cell; _grid.Height = 8 * Cell;
                _gridCells = new Border[w * 8]; _gridW = w;
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var cell = new Border { Width = Cell - 3, Height = Cell - 3, CornerRadius = new CornerRadius(4), IsHitTestVisible = false };
                        Canvas.SetLeft(cell, x * Cell + 1); Canvas.SetTop(cell, y * Cell + 1);
                        _grid.Children.Add(cell);
                        _gridCells[y * w + x] = cell;
                    }
            }
            _frame = Math.Max(0, Math.Min(_frame, _cur.Frames.Count - 1));
            int prevF = _frame > 0 ? _frame - 1 : (_cur.Frames.Count > 1 ? _cur.Frames.Count - 1 : -1);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = _cur.Pixel(_frame, x, y);
                    Brush b;
                    if (!c.IsOff) b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                    else
                    {
                        var p = _onion && prevF >= 0 ? _cur.Pixel(prevF, x, y) : Rgb.Off;
                        b = p.IsOff ? Kit.B(Color.FromRgb(0x1A, 0x1A, 0x1A)) : new SolidColorBrush(Color.FromArgb(70, p.R, p.G, p.B));
                    }
                    _gridCells[y * w + x].Background = b;
                }
            _frameLabel.Text = (_frame + 1) + " / " + _cur.Frames.Count;
        }

        // ---------------------------------------------------------------- editeur de texte
        void BuildTextPanel(LightBoxSettings s, Action save)
        {
            _textPanel = new StackPanel();
            var tb = Kit.Str(() => _cur == null ? "" : _cur.Text, v => { if (_cur != null) _cur.Text = v; }, save, 320);
            _textBoxes.Add(tb);
            _textPanel.Children.Add(Kit.Row("Texte", tb));
            _textPanel.Children.Add(Kit.Hint("Valeurs du jeu entre accolades : {Position} {Tour} {Tours} {ToursRestants} {Vitesse} {Rapport} {Regime} {Essence} {Voitures} {Heure}, " +
                "ou n'importe quelle propriété SimHub : {DataCorePlugin.GameData.BestLapTime}. Format : {Essence:0.0}. Couleur : {#FF2020} change la couleur de la suite. " +
                "Ex. : « P{Position} », « {#00DC3C}L{Tour}{#FFFFFF}/{Tours} », « GO GO GO! »."));
            _textNow = Kit.Text("");
            _textPanel.Children.Add(Kit.Row("Affiche en ce moment", _textNow));
            _textPanel.Children.Add(_boundText);
            var vy = new ComboBox { Width = 120 };
            vy.Items.Add("Auto"); for (int i = 0; i < 8; i++) vy.Items.Add("Ligne " + (i + 1));
            vy.SelectionChanged += (o, e) => { if (_busy || _cur == null || vy.SelectedIndex < 0) return; _cur.TextY = vy.SelectedIndex - 1; save(); };
            _textPanel.Children.Add(Kit.Row("Position verticale", vy));
            _textY = vy;
        }

        readonly List<TextBox> _textBoxes = new List<TextBox>(), _penBoxes = new List<TextBox>();
        readonly List<Border> _penSwatches = new List<Border>();
        ComboBox _textY;

        /// <summary>Recharge l'editeur pour la creation choisie (les controles relisent leurs valeurs).</summary>
        void RefreshEditor(LightBoxSettings s)
        {
            _editor.Visibility = _cur == null ? Visibility.Collapsed : Visibility.Visible;
            if (_cur == null) return;
            _crName.Text = _cur.Name;
            _drawPanel.Visibility = _cur.Kind == LbKind.Drawing ? Visibility.Visible : Visibility.Collapsed;
            _textPanel.Visibility = _cur.Kind == LbKind.Text ? Visibility.Visible : Visibility.Collapsed;
            foreach (var t in _textBoxes) t.Text = _cur.Text;
            _busy = true;
            try { _textY.SelectedIndex = _cur.TextY + 1; } finally { _busy = false; }
            // cases a cocher / jauges : reconstruites pour relire la creation choisie
            RebuildBound(s);
            PaintGrid(s);
        }

        readonly StackPanel _boundDraw = new StackPanel(), _boundText = new StackPanel();

        /// <summary>Les jauges et cases a cocher de Kit lisent leur valeur a la creation : on les recree pour la creation choisie.</summary>
        void RebuildBound(LightBoxSettings s)
        {
            Action save = () => { s.Sanitize(); _m.Save(); };
            var c = _cur;
            _boundDraw.Children.Clear();
            _boundDraw.Children.Add(Kit.Row("Vitesse de l'animation", new Gauge(() => c.Fps, v => c.Fps = v, save, 0.5, 30, 0.5, "img/s")));
            _boundDraw.Children.Add(Kit.Check("En boucle (sinon reste sur la dernière image)", c.Loop, v => { c.Loop = v; save(); }));
            _boundText.Children.Clear();
            _boundText.Children.Add(ColorRow("Couleur de départ", () => c.TextColor, v => c.TextColor = v, save));
            _boundText.Children.Add(Kit.Row("Défilement (0 = fixe, centré)", new Gauge(() => c.TextSpeed, v => c.TextSpeed = v, save, 0, 30, 1, "col/s")));
            _boundText.Children.Add(Kit.Check("Petite police 3×5 (2 caractères sur une matrice 8×8)", c.SmallFont, v => { c.SmallFont = v; save(); }));
        }

        // ---------------------------------------------------------------- import / export
        void ImportImage(LightBoxSettings s, Action save)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Images (*.png;*.gif;*.jpg;*.jpeg;*.bmp)|*.png;*.gif;*.jpg;*.jpeg;*.bmp", Title = "Importer une image ou un GIF animé" };
            if (dlg.ShowDialog() != true) return;
            bool cover = MessageBox.Show("Remplir toute la LightBox (les bords de l'image sont coupés) ?\n\nOui : remplir    Non : image entière (bandes noires)", "AVIX LightBox", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
            double fps;
            var frames = LightBoxImport.Load(dlg.FileName, s.Width, cover, out fps);
            if (frames.Count == 0) { MessageBox.Show("Image illisible.", "AVIX LightBox"); return; }
            string name = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            AddCreation(s, save, new LbCreation { Name = name, Kind = LbKind.Drawing, Frames = frames, Fps = fps });
        }

        void ExportCreation()
        {
            if (_cur == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Création LightBox AviX (*.avixlb)|*.avixlb", FileName = Safe(_cur.Name) + ".avixlb", Title = "Exporter la création" };
            if (dlg.ShowDialog() != true) return;
            System.IO.File.WriteAllText(dlg.FileName, JsonConvert.SerializeObject(_cur, Formatting.Indented));
        }

        void ImportCreation(LightBoxSettings s, Action save)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Création LightBox AviX (*.avixlb)|*.avixlb|Tous les fichiers (*.*)|*.*", Title = "Importer une création" };
            if (dlg.ShowDialog() != true) return;
            var c = JsonConvert.DeserializeObject<LbCreation>(System.IO.File.ReadAllText(dlg.FileName));
            if (c == null) { MessageBox.Show("Fichier illisible.", "AVIX LightBox"); return; }
            c.Id = "";
            AddCreation(s, save, c);
        }

        static string Safe(string n)
        {
            foreach (var ch in System.IO.Path.GetInvalidFileNameChars()) n = n.Replace(ch, '_');
            return string.IsNullOrWhiteSpace(n) ? "creation" : n;
        }

        // ============================================================================ scenes perso (regles)
        void BuildRules(StackPanel page, LightBoxSettings s, Action save)
        {
            var sec = Kit.Section(page, "Scènes perso");
            sec.Children.Add(Kit.Hint("« Quand … alors affiche ma création. » Une condition sur n'importe quelle propriété SimHub (essence basse, dernier tour, P1, meilleur tour…), " +
                "un bouton du volant, ou toujours. Plein écran (rangée dans l'ordre de priorité, plus bas) ou par-dessus la scène en cours."));
            _rulesBox = new StackPanel();
            sec.Children.Add(_rulesBox);
            var add = new WrapPanel();
            add.Children.Add(Kit.Btn("+ Nouvelle scène perso", () =>
            {
                var r = new LbRule { Name = "Scène " + (s.Rules.Count + 1), CreationId = _cur != null ? _cur.Id : (s.Creations.Count > 0 ? s.Creations[0].Id : "") };
                r.Sanitize(); s.Rules.Add(r); save(); RefreshRules(s, save);
            }));
            add.Children.Add(Kit.Btn("Exemple : essence basse", () =>
            {
                var c = new LbCreation { Name = "Essence !", Kind = LbKind.Text, Text = "{#FF2020}FUEL {Essence:0.0}", TextSpeed = 10, SmallFont = false };
                c.Sanitize(); s.Creations.Add(c);
                var r = new LbRule { Name = "Essence basse", Trigger = LbTrigger.Property, Property = "DataCorePlugin.GameData.Fuel", Op = LbOp.Less, Value = "5", CreationId = c.Id, AlsoIdle = false };
                r.Sanitize(); s.Rules.Add(r); save(); RefreshCreations(s); RefreshRules(s, save);
            }));
            add.Children.Add(Kit.Btn("Exemple : bouton « GG »", () =>
            {
                var c = new LbCreation { Name = "GG", Kind = LbKind.Text, Text = "{#00DC3C}GG!", TextSpeed = s.Width <= 8 ? 10 : 0, SmallFont = false };
                c.Sanitize(); s.Creations.Add(c);
                var r = new LbRule { Name = "GG (bouton 1)", Trigger = LbTrigger.Button, Button = 1, Duration = 3, CreationId = c.Id };
                r.Sanitize(); s.Rules.Add(r); save(); RefreshCreations(s); RefreshRules(s, save);
            }));
            sec.Children.Add(add);
            sec.Children.Add(Kit.Hint("Bouton du volant : dans SimHub > Contrôles et événements, associe ton bouton à l'action AviX.LightBox.Perso1 (… Perso8)."));
            RefreshRules(s, save);
        }

        void RefreshRules(LightBoxSettings s, Action save)
        {
            if (_rulesBox == null) return;
            _rulesBox.Children.Clear();
            _ruleRefreshers.Clear();
            _comboRefreshers.RemoveAll(a => a.Target is RuleTag);
            foreach (var rule in s.Rules.ToList()) _rulesBox.Children.Add(RuleCard(rule, s, save));
            if (s.Rules.Count == 0) _rulesBox.Children.Add(Kit.Hint("Aucune scène perso pour l'instant."));
            if (_fillPriority != null) _fillPriority();
        }

        sealed class RuleTag { public Action Refresh; public void Run() { Refresh(); } }

        UIElement RuleCard(LbRule r, LightBoxSettings s, Action save)
        {
            var box = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var en = Kit.Check("Activée", r.Enabled, v => { r.Enabled = v; save(); });
            en.Margin = new Thickness(0, 8, 12, 0);
            head.Children.Add(en);
            head.Children.Add(Kit.Str(() => r.Name, v => r.Name = v, () => { save(); if (_fillPriority != null) _fillPriority(); }, 200));
            var del = Kit.Btn("Supprimer", () => { s.Rules.Remove(r); save(); RefreshRules(s, save); });
            del.Margin = new Thickness(12, 0, 0, 0);
            head.Children.Add(del);
            box.Children.Add(head);

            var trig = new ComboBox { Width = 260 };
            trig.Items.Add("Une propriété SimHub…"); trig.Items.Add("Un bouton du volant"); trig.Items.Add("Toujours");
            trig.SelectedIndex = (int)r.Trigger;
            box.Children.Add(Kit.Row("Quand", trig));

            // condition sur une propriete
            var propBox = new StackPanel();
            var prop = Kit.Str(() => r.Property, v => r.Property = v, save, 330);
            propBox.Children.Add(Kit.Row("Propriété (ou raccourci : Essence, Position…)", prop));
            var cond = new StackPanel { Orientation = Orientation.Horizontal };
            var op = new ComboBox { Width = 150 };
            foreach (var o in new[] { "plus grand que", "plus grand ou égal à", "plus petit que", "plus petit ou égal à", "égal à", "différent de", "contient", "est vrai (≠ 0)", "est faux (= 0)" }) op.Items.Add(o);
            op.SelectedIndex = (int)r.Op;
            op.SelectionChanged += (o, e) => { if (op.SelectedIndex >= 0) { r.Op = (LbOp)op.SelectedIndex; save(); } };
            cond.Children.Add(op);
            var val = Kit.Str(() => r.Value, v => r.Value = v, save, 90);
            val.Margin = new Thickness(8, 0, 0, 0);
            cond.Children.Add(val);
            propBox.Children.Add(Kit.Row("Condition", cond));
            var now = Kit.Hint("");
            propBox.Children.Add(now);
            _ruleRefreshers.Add(() =>
            {
                if (r.Trigger != LbTrigger.Property) return;
                object v = _m.PropertyNow(r.Property);
                double st;
                bool on = LightBoxRenderer.RuleActive(r, new LightBoxInput { Props = new Dictionary<string, object> { { LbProps.Resolve(r.Property), v } } }, out st);
                now.Text = "Valeur en ce moment : " + (v == null ? "(introuvable ou jeu fermé)" : LbProps.Format(v, null)) + "  →  " + (on ? "condition VRAIE (affichée)" : "condition fausse");
            });

            // bouton du volant
            var btnBox = new StackPanel();
            var slot = new ComboBox { Width = 200 };
            for (int i = 1; i <= LbIds.Buttons; i++) slot.Items.Add("Perso" + i + " (AviX.LightBox.Perso" + i + ")");
            slot.SelectedIndex = r.Button - 1;
            slot.SelectionChanged += (o, e) => { if (slot.SelectedIndex >= 0) { r.Button = slot.SelectedIndex + 1; save(); } };
            btnBox.Children.Add(Kit.Row("Action", slot));
            btnBox.Children.Add(Kit.Row("Durée affichée (0 = interrupteur)", new Gauge(() => r.Duration, v => r.Duration = v, save, 0, 60, 0.5, "s")));
            btnBox.Children.Add(Kit.Btn("Tester (comme un appui)", () => _m.PressButton(r.Button)));

            Action showTrig = () =>
            {
                propBox.Visibility = r.Trigger == LbTrigger.Property ? Visibility.Visible : Visibility.Collapsed;
                btnBox.Visibility = r.Trigger == LbTrigger.Button ? Visibility.Visible : Visibility.Collapsed;
            };
            trig.SelectionChanged += (o, e) => { if (trig.SelectedIndex >= 0) { r.Trigger = (LbTrigger)trig.SelectedIndex; save(); showTrig(); } };
            showTrig();
            box.Children.Add(propBox);
            box.Children.Add(btnBox);

            box.Children.Add(Kit.Row("Afficher", CreationCombo(s, () => r.CreationId, v => { r.CreationId = v; save(); }, "(rien)", true)));
            box.Children.Add(Kit.Check("Par-dessus la scène en cours (LED éteintes de la création = transparentes)", r.Overlay, v => { r.Overlay = v; save(); }));
            box.Children.Add(Kit.Check("Aussi hors course (jeu fermé, menus)", r.AlsoIdle, v => { r.AlsoIdle = v; save(); }));
            return new Border { BorderBrush = Kit.B(Color.FromRgb(0x33, 0x33, 0x33)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10), Margin = new Thickness(0, 6, 0, 6), Child = box };
        }

        /// <summary>Liste deroulante des creations (mise a jour quand on ajoute / renomme / supprime une creation).</summary>
        ComboBox CreationCombo(LightBoxSettings s, Func<string> get, Action<string> set, string none, bool forRule = false)
        {
            var cb = new ComboBox { Width = 260 };
            var ids = new List<string>();
            Action fill = () =>
            {
                bool was = _busy; _busy = true;
                try
                {
                    cb.Items.Clear(); ids.Clear();
                    cb.Items.Add(none); ids.Add("");
                    foreach (var c in s.Creations) { cb.Items.Add(c.Name); ids.Add(c.Id); }
                    int i = ids.IndexOf(get() ?? "");
                    cb.SelectedIndex = i < 0 ? 0 : i;
                }
                finally { _busy = was; }
            };
            cb.SelectionChanged += (o, e) => { if (_busy || cb.SelectedIndex < 0 || cb.SelectedIndex >= ids.Count) return; set(ids[cb.SelectedIndex]); };
            fill();
            if (forRule) { var tag = new RuleTag { Refresh = fill }; _comboRefreshers.Add(tag.Run); }
            else _comboRefreshers.Add(fill);
            return cb;
        }

        // ============================================================================ apparence
        void BuildLooks(StackPanel page, LightBoxSettings s, Action save)
        {
            var sec = Kit.Section(page, "Apparence des scènes");
            sec.Children.Add(Kit.Hint("Remplace le dessin AviX d'une scène par une de tes créations (ex. ton propre drapeau jaune, un logo pour le pit limiter)."));
            sec.Children.Add(Kit.Row("Fond en course (derrière le rapport)", CreationCombo(s, () => s.BackgroundCreationId, v => { s.BackgroundCreationId = v; save(); }, "Aucun")));
            sec.Children.Add(Kit.Row("Luminosité du fond", new Gauge(() => s.BackgroundDim, v => s.BackgroundDim = v, save, 5, 100, 5, "%")));
            foreach (var key in LbSkins.Keys)
            {
                string k = key;
                sec.Children.Add(Kit.Row(LbSkins.Label(k), CreationCombo(s, () => { string id; return s.Skins.TryGetValue(k, out id) ? id : ""; },
                    v => { if (v == "") s.Skins.Remove(k); else s.Skins[k] = v; save(); }, "AviX (d'origine)")));
            }
        }

        // ============================================================================ timer : apercu anime, valeurs actuelles
        void RefreshStudio(LightBoxSettings s)
        {
            if (_cur == null || _mini == null) return;
            var inp = new LightBoxInput { Time = _m.Now, Props = PropsFor(_cur), Clock = DateTime.Now };
            var f = LightBoxRenderer.RenderCreation(_cur, inp, s, _miniStart);
            if (_miniW != f.Width || _miniDots.Length != f.Pixels.Length)
            {
                _mini.Children.Clear();
                _mini.Width = f.Width * 12; _mini.Height = f.Height * 12;
                _miniDots = new Border[f.Pixels.Length]; _miniW = f.Width;
                for (int y = 0; y < f.Height; y++)
                    for (int x = 0; x < f.Width; x++)
                    {
                        var d = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5) };
                        Canvas.SetLeft(d, x * 12 + 1); Canvas.SetTop(d, y * 12 + 1);
                        _mini.Children.Add(d); _miniDots[y * f.Width + x] = d;
                    }
            }
            for (int i = 0; i < f.Pixels.Length; i++)
            {
                var c = f.Pixels[i];
                _miniDots[i].Background = c.IsOff ? Kit.B(Color.FromRgb(0x1A, 0x1A, 0x1A)) : new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            }
            if (_cur.Kind == LbKind.Text && _textNow != null) _textNow.Text = "« " + LightBoxRenderer.ExpandText(_cur.Text, inp).Trim() + " »";
            foreach (var r in _ruleRefreshers) { try { r(); } catch (Exception) { } }
        }

        Dictionary<string, object> PropsFor(LbCreation c)
        {
            var d = new Dictionary<string, object>();
            if (c.Kind != LbKind.Text) return d;
            foreach (var tok in LbProps.Tokens(c.Text))
            {
                string n = tok; int k = n.IndexOf(':'); if (k >= 0) n = n.Substring(0, k);
                n = LbProps.Resolve(n);
                if (n.IndexOf('.') > 0 && !d.ContainsKey(n)) d[n] = _m.PropertyNow(n);
            }
            return d;
        }
    }
}
