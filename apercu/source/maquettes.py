# -*- coding: utf-8 -*-
# MAQUETTES HTML des onglets d'AviX (WPF ne tourne pas sous Linux).
# Reprend les couleurs, polices, tailles et dispositions du code WPF (Host/Theme.cs, Host/ThemeControls.cs et les pages).
# Rendu PNG : node rendu.js (Playwright / Chromium). Ce ne sont PAS des captures du vrai plugin.
import os, html

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.abspath(os.path.join(HERE, '..', '..', 'AviX', 'Resources', 'Theme', 'fonts'))
E = html.escape

CSS = """
@font-face { font-family: 'Orbitron AVIX'; src: url('file://%(f)s/Orbitron-Black.ttf'); font-weight: 800; }
@font-face { font-family: 'Rajdhani'; src: url('file://%(f)s/Rajdhani-Bold.ttf'); font-weight: 700; }
@font-face { font-family: 'Rajdhani'; src: url('file://%(f)s/Rajdhani-SemiBold.ttf'); font-weight: 600; }
@font-face { font-family: 'DM Sans'; src: url('file://%(f)s/DMSans-Regular.ttf'); font-weight: 400; }
@font-face { font-family: 'DM Sans'; src: url('file://%(f)s/DMSans-Bold.ttf'); font-weight: 600 700; }
* { box-sizing: border-box; }
body { margin: 0; background: #0A0A0A; color: #F0F0F0; font-family: 'DM Sans', 'Segoe UI', sans-serif; font-size: 13px; }
.frame { display: flex; min-height: 100vh; }
.side { width: 210px; background: #202020; border-right: 1px solid #111; padding: 14px 0; flex: none; position: relative; }
.side .brand { color: #DDD; font: 600 15px 'Segoe UI', sans-serif; padding: 4px 18px 16px; letter-spacing: .5px; }
.side .it { color: #BBB; font: 13px 'Segoe UI', sans-serif; padding: 9px 18px; display: flex; align-items: center; gap: 10px; }
.side .it i { width: 16px; height: 16px; border: 1.5px solid #888; border-radius: 4px; display: inline-block; }
.side .it.on { background: #2E2E2E; color: #FFF; border-left: 3px solid #C1C107; padding-left: 15px; }
.side .it img { width: 16px; height: 16px; }
.side .note { position: absolute; bottom: 14px; left: 14px; right: 14px; color: #C1C107; font: 700 11px 'Rajdhani'; letter-spacing: .5px; border: 1px dashed #5a5a10; border-radius: 6px; padding: 6px 8px; text-transform: uppercase; }
.main { flex: 1; min-width: 0; background: #0A0A0A; }
.tabbar { background: #141414; border-bottom: 1px solid #2A2A2A; padding: 0 20px; display: flex; align-items: flex-end; }
.tabbar img.logo { height: 30px; margin: 8px 20px 8px 0; align-self: center; }
.tab { padding: 0 12px; cursor: pointer; }
.tab .ln { display: flex; align-items: center; margin: 14px 0 10px; }
.tab .dot { width: 7px; height: 7px; border-radius: 4px; margin-right: 8px; background: #5A5A5A; }
.tab .t { font: 700 15px 'Rajdhani'; text-transform: uppercase; color: #AAAAAA; letter-spacing: .2px; }
.tab .ul { height: 3px; border-radius: 2px; background: transparent; }
.tab.on .t { color: #F0F0F0; } .tab.on .ul { background: #C1C107; }
.page { padding: 20px 24px 24px; max-width: 1240px; }
.title { font-family: 'Orbitron AVIX'; font-weight: 800; text-transform: uppercase; color: #F0F0F0; }
.acc { color: #C1C107; }
.hdr { display: flex; align-items: center; }
.hdr .l { flex: 1; }
.sub { display: flex; align-items: center; margin-top: 8px; gap: 12px; }
.chip { background: #C1C107; color: #000; font: 700 13px 'Rajdhani'; border-radius: 20px; padding: 1px 9px 2px; border: 1px solid #C1C107; }
.muted { color: #AAAAAA; } .body { font-size: 13px; line-height: 19px; }
.bar { height: 3px; border-radius: 3px; margin: 16px 0 20px; background: linear-gradient(90deg, #8A8A05, #C1C107); }
.card { background: #141414; border: 1px solid #2A2A2A; border-radius: 14px; padding: 18px 20px 20px; margin-bottom: 16px; }
.st { font-family: 'Orbitron AVIX'; font-weight: 800; font-size: 15px; text-transform: uppercase; }
.st + .tr { width: 34px; height: 3px; border-radius: 3px; background: #C1C107; margin: 8px 0 12px; }
.st + .tr.s { margin-bottom: 8px; }
.stsub { color: #AAA; line-height: 19px; margin-bottom: 12px; }
.cols { display: grid; gap: 16px; align-items: start; }
.lab { font: 700 13px 'Rajdhani'; text-transform: uppercase; color: #AAAAAA; }
.fr { display: grid; align-items: center; margin: 4px 0; }
.fr .lab { padding-right: 12px; }
.hint { color: #AAA; font-size: 12px; margin-top: 4px; }
.btn { display: inline-block; border: 1.5px solid #2A2A2A; border-radius: 9px; padding: 8px 16px; margin: 4px 8px 4px 0; font: 600 13px 'DM Sans'; color: #F0F0F0; background: transparent; white-space: nowrap; }
.btn.p { background: #C1C107; border-color: #C1C107; color: #000; font-weight: 700; }
.btnrow { margin-top: 8px; display: flex; flex-wrap: wrap; }
.tb { display: inline-block; background: #1C1C1C; border: 1px solid #2A2A2A; color: #F0F0F0; padding: 5px 7px; min-height: 30px; font: 13px Consolas, 'DejaVu Sans Mono', monospace; vertical-align: middle; }
.tb.b { font-family: 'DM Sans'; }
.cb2 { display: inline-flex; align-items: center; justify-content: space-between; background: #1C1C1C; border: 1px solid #2A2A2A; color: #F0F0F0; height: 32px; padding: 0 10px; font: 13px 'DM Sans'; vertical-align: middle; }
.cb2:after { content: ''; width: 7px; height: 7px; border-right: 1.5px solid #AAA; border-bottom: 1.5px solid #AAA; transform: rotate(45deg); margin: -4px 0 0 12px; }
.chk { display: flex; align-items: center; margin: 4px 0; }
.chk .bx { width: 18px; height: 18px; border-radius: 5px; border: 1.5px solid #2A2A2A; background: #1C1C1C; margin-right: 10px; flex: none; position: relative; }
.chk .bx.on { background: #C1C107; border-color: #C1C107; }
.chk .bx.on:after { content: ''; position: absolute; left: 5px; top: 1px; width: 5px; height: 10px; border-right: 2.4px solid #000; border-bottom: 2.4px solid #000; transform: rotate(45deg); }
.tg { width: 44px; height: 24px; border-radius: 12px; border: 1.5px solid #2A2A2A; background: #1C1C1C; padding: 2px; display: flex; flex: none; }
.tg .k { width: 17px; height: 17px; border-radius: 9px; background: #AAA; margin: auto 0; }
.tg.on { background: #C1C107; border-color: #C1C107; justify-content: flex-end; } .tg.on .k { background: #000; }
.tg.dis { opacity: .4; }
.trow { display: grid; grid-template-columns: auto 1fr auto; align-items: center; margin: 6px 0; }
.trow .tt { font: 700 17px 'Rajdhani'; text-transform: uppercase; }
.pill { display: inline-flex; align-items: center; border-radius: 14px; padding: 4px 12px 5px 10px; border: 1px solid; font: 700 13px 'Rajdhani'; max-width: 460px; }
.pill .d { width: 8px; height: 8px; border-radius: 4px; margin-right: 8px; flex: none; }
.sep { height: 1px; background: #2A2A2A; margin: 6px 0; }
.cf { display: inline-flex; align-items: center; }
.cf .sw { width: 30px; height: 30px; border-radius: 7px; border: 1.5px solid #2A2A2A; margin-right: 8px; }
.cf .tb { width: 96px; }
.sl { display: grid; grid-template-columns: 1fr 64px; align-items: center; }
.sl .trk { height: 4px; background: #3A3A3A; border-radius: 2px; position: relative; }
.sl .fill { position: absolute; left: 0; top: 0; bottom: 0; background: #C1C107; border-radius: 2px; }
.sl .th { position: absolute; top: -6px; width: 16px; height: 16px; border-radius: 8px; background: #C1C107; margin-left: -8px; }
.sl .v { text-align: right; font: 700 15px 'Rajdhani'; color: #C1C107; }
.pills span { display: inline-block; border: 1px solid #2A2A2A; background: #1C1C1C; border-radius: 16px; padding: 5px 14px 6px; margin: 0 8px 8px 0; font: 700 14px 'Rajdhani'; text-transform: uppercase; }
.pills span.on { background: #C1C107; border-color: #C1C107; color: #000; }
.footer { text-align: center; color: #5A5A5A; font: 700 12px 'Rajdhani'; margin-top: 8px; letter-spacing: .3px; }
table.dg { width: 100%%; border-collapse: collapse; border: 1px solid #2A2A2A; background: #141414; font-size: 13px; }
table.dg th { background: #1C1C1C; color: #AAA; font: 700 13px 'Rajdhani'; text-align: left; padding: 6px 8px; border-right: 1px solid #2A2A2A; border-bottom: 1px solid #2A2A2A; }
table.dg td { padding: 0 6px; height: 32px; border-bottom: 1px solid #2A2A2A; }
table.dg tr:nth-child(odd) td { background: #181818; }
table.dg tr.sel td { background: #2A2A08; }
.mono { font-family: Consolas, 'DejaVu Sans Mono', monospace; font-size: 12px; }
""" % {'f': FONTS}

LEVEL = {'ok': '#2ED06E', 'warn': '#FF9A2E', 'err': '#FF5050', 'n': '#AAAAAA', 'acc': '#C1C107'}

def rgba(hexc, a):
    h = hexc.lstrip('#'); return 'rgba(%d,%d,%d,%.3f)' % (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a / 255.0)

def pill(text, lvl='n'):
    c = LEVEL[lvl]
    return '<span class="pill" style="background:%s;border-color:%s;color:%s"><span class="d" style="background:%s"></span>%s</span>' % (
        rgba(c, 26), rgba(c, 140), '#AAAAAA' if lvl == 'n' else c, c, E(text))

def toggle(on, dis=False): return '<div class="tg%s%s"><div class="k"></div></div>' % (' on' if on else '', ' dis' if dis else '')
def title(t, size): return '<div class="title" style="font-size:%dpx">%s</div>' % (size, E(t))
def two(a, b, c, size=26):
    return '<div class="title" style="font-size:%dpx">%s<span class="acc">%s</span>%s</div>' % (size, E(a), E(b), E(c))
def chip(t): return '<span class="chip">%s</span>' % E(t)
def body(t, muted=True): return '<div class="body%s">%s</div>' % (' muted' if muted else '', t)
def section(t, sub=None):
    return '<div class="st">%s</div><div class="tr%s"></div>%s' % (E(t), ' s' if sub else '', '<div class="stsub">%s</div>' % sub if sub else '')
def card(t, sub, *inner, style=''):
    return '<div class="card" style="%s">%s%s</div>' % (style, section(t, sub) if t else '', ''.join(inner))
def cols(*items, w=None):
    w = w or ' '.join(['1fr'] * len(items))
    return '<div class="cols" style="grid-template-columns:%s">%s</div>' % (w, ''.join('<div>%s</div>' % i for i in items))
def lab(t): return '<span class="lab">%s</span>' % E(t)
def field(label, ctrl, w=220, hint=None):
    return '<div class="fr" style="grid-template-columns:%dpx 1fr">%s<div>%s%s</div></div>' % (w, lab(label), ctrl, '<div class="hint">%s</div>' % hint if hint else '')
def btn(t, p=False): return '<span class="btn%s">%s</span>' % (' p' if p else '', E(t))
def btnrow(*b): return '<div class="btnrow">%s</div>' % ''.join(b)
def tb(v, w=90, bodyfont=True): return '<span class="tb%s" style="width:%dpx">%s</span>' % (' b' if bodyfont else '', w, E(v))
def combo(v, w=260): return '<span class="cb2" style="width:%s">%s</span>' % ('100%' if w == 0 else '%dpx' % w, E(v))
def check(t, on=True, mt=4): return '<div class="chk" style="margin-top:%dpx"><span class="bx%s"></span>%s</div>' % (mt, ' on' if on else '', E(t))
def colorf(hexc): return '<span class="cf"><span class="sw" style="background:%s"></span><span class="tb">%s</span></span>' % (hexc, hexc)
def slider(frac, val, maxw=None):
    return '<div class="sl" style="%s"><div class="trk"><div class="fill" style="width:%d%%"></div><div class="th" style="left:%d%%"></div></div><div class="v">%s</div></div>' % (
        'max-width:%dpx' % (maxw + 64) if maxw else '', frac * 100, frac * 100, E(val))
def trow(on, t, desc, right='', dis=False):
    return '<div class="trow">%s<div style="margin:0 12px 0 14px"><div class="tt">%s</div>%s</div>%s</div>' % (
        toggle(on, dis), E(t), '<div class="body muted" style="margin-top:2px">%s</div>' % E(desc) if desc else '', right)
def pills(items, sel): return '<div class="pills">%s</div>' % ''.join('<span%s>%s</span>' % (' class="on"' if i == sel else '', E(x)) for i, x in enumerate(items))
def footer(): return '<div class="footer">AVIX 3D  ·  SIMRACING &amp; IMPRESSION 3D  ·  AVIX3D.COM</div>'
def page_header(a, b, c, version, tagline, right=''):
    s = '<div class="hdr"><div class="l">%s<div class="sub">%s%s</div></div>%s</div><div class="bar"></div>' % (
        two(a, b, c), chip(version) if version else '', '<span class="body muted">%s</span>' % E(tagline) if tagline else '', '<div style="margin-left:16px">%s</div>' % right if right else '')
    return s

TABS = [('Général', None), ('Button Box', 'ok'), ('Brake Coach', 'ok'), ('Track Map', 'warn'), ('Wind', 'ok'), ('LED Dash', 'ok'), ('LMU Dash Switcher', 'ok')]

def frame(active, content):
    tabs = ''.join('<div class="tab%s"><div class="ln">%s<span class="t">%s</span></div><div class="ul"></div></div>' % (
        ' on' if t == active else '', '' if d is None else '<span class="dot" style="background:%s"></span>' % LEVEL[d], E(t)) for t, d in TABS)
    side = ''.join('<div class="it%s">%s%s</div>' % (' on' if x == 'AviX' else '', '<img src="avix_icon24.png">' if x == 'AviX' else '<i></i>', x)
                   for x in ['Accueil', 'Jeux', 'Dash Studio', 'Appareils', 'Effets LED', 'ShakeIt', 'Contrôles et événements', 'Arduino', 'AviX', 'Plugins'])
    return '''<!doctype html><html><head><meta charset="utf-8"><style>%s</style></head><body><div class="frame">
<div class="side"><div class="brand">SimHub</div>%s<div class="note">Maquette HTML du code WPF<br>(menu SimHub simplifié)</div></div>
<div class="main"><div class="tabbar"><img class="logo" src="avix_logo_600.png">%s</div><div class="page">%s</div></div></div></body></html>''' % (CSS, side, tabs, content)

# ------------------------------------------------------------------------------------------------ onglets
def general():
    mods = [
        ('Button Box', 'Couleurs, animations et bascules des 16 boutons de la button box AVIX (liaison USB directe).', True, 'En marche', 'ok', False),
        ('Brake Coach', 'Coach de freinage : compare ton point de freinage à ta référence et expose des couleurs de LED.', True, 'En marche', 'ok', False),
        ('Track Map', 'Écran LED 64×64 : apprend le tracé du circuit et affiche pilote, rival et voitures (Wi-Fi ou USB).', True, 'En marche', 'ok', False),
        ('Wind', "Ventilation qui s'adapte à la vitesse : pilote l'Arduino AVIX Wind ou expose les valeurs à SimHub.", True, 'En marche', 'ok', False),
        ('LED Dash', 'Couleur de chaque LED des dashboards AVIX : shift-lights, drapeaux, limiteur, carburant, animation de démarrage.', True, 'En marche', 'ok', False),
        ('LMU Dash Switcher', 'Change automatiquement le dashboard de tes écrans selon la voiture pilotée dans Le Mans Ultimate.', True, 'En marche', 'ok', False),
    ]
    rows = []
    for i, (t, d, on, st, lv, dis) in enumerate(mods):
        if i: rows.append('<div class="sep"></div>')
        rows.append(trow(on, t, d, pill(st, lv), dis))
    rows.append('<div style="margin-top:10px;font:700 14px Rajdhani;color:#C1C107">LMU Dash Switcher activé.</div>')
    logo = '<div class="hdr"><img src="avix_logo_600.png" style="height:96px"><div class="l" style="margin-left:24px">%s<div class="sub">%s<span class="body muted">Tous tes produits AVIX 3D dans un seul plugin SimHub.</span></div></div></div><div class="bar"></div>' % (title('Suite', 30), chip('v1.0'))
    corr = '<div style="display:grid;grid-template-columns:auto 1fr;gap:4px 12px">' + ''.join('<span class="mono muted">%s</span><span class="mono">→  %s</span>' % (a, b) for a, b in [
        ('AvixButtonBoxPlugin.X', 'AviX.ButtonBox.X'), ('AvixBrakeCoach.X', 'AviX.BrakeCoach.X'),
        ('AvixTrackMap.X', 'AviX.TrackMap.X'), ('AvixLmuDashPlugin.X', 'AviX.LmuDashSwitcher.X')]) + '</div>'
    names = card('Noms des propriétés', "Tes profils LED et dashboards utilisent les anciens noms : garde « Les deux » tant qu'ils ne sont pas mis à jour.",
                 combo('Les deux : anciens noms + nouveaux noms (conseillé)', 0),
                 '<div class="muted" style="margin-top:10px">Publié : 141 ancien(s) nom(s), 316 nouveau(x) nom(s).</div>',
                 '<div style="margin-top:12px">%s</div>' % corr,
                 '<div class="body muted" style="font-size:12px;margin-top:10px">Wind et LED Dash sont nouveaux : ils n\'ont que les noms AviX.Wind.… et AviX.DashLeds.…  Table complète et script de mise à jour des profils : GUIDE.md, section 6.</div>')
    mig = card('Anciens réglages', 'Au premier lancement, la suite reprend les réglages des anciens plugins. Les anciens fichiers ne sont pas modifiés.',
               ''.join('<div class="body muted" style="font-size:12px;margin:2px 0">✓  %s</div>' % E(l) for l in [
                   '2026-12-01 21:40 : Button Box : réglages repris de C:\\Program Files (x86)\\SimHub\\PluginsData\\Common\\AvixButtonBoxPlugin.Reglages.json',
                   '2026-12-01 21:40 : LMU Dash Switcher : réglages repris de C:\\Program Files (x86)\\SimHub\\PluginsData\\Common\\AvixLmuDashPlugin.AvixLmuDashSettings.json']),
               btnrow(btn('Reprendre à nouveau les anciens réglages'), btn('Ouvrir le dossier des réglages')))
    return frame('Général', logo + card('Modules', "Un module désactivé ne fait rien : pas de port USB ouvert, pas de thread, pas de calcul. Le changement s'applique tout de suite.", *rows)
                 + cols(names, mig) + footer())

def general_legacy():
    # variante : ancien plugin encore installe
    logo = '<div class="hdr"><img src="avix_logo_600.png" style="height:96px"><div class="l" style="margin-left:24px">%s<div class="sub">%s<span class="body muted">Tous tes produits AVIX 3D dans un seul plugin SimHub.</span></div></div></div><div class="bar"></div>' % (title('Suite', 30), chip('v1.0'))
    red = '''<div class="card" style="background:#1A1010;border-color:rgba(255,80,80,.67)"><div class="title" style="font-size:15px;color:#FF5050">Ancien plugin détecté</div>
<div style="width:34px;height:3px;border-radius:3px;background:#FF5050;margin:8px 0 12px"></div>
<div class="body" style="color:#F0F0F0">• LMU Dash Switcher : C:\\Program Files (x86)\\SimHub\\AvixLmuDashSwitcher.dll est présent<br><br>Ces modules sont en pause pour éviter les doublons. Ferme SimHub, lance « Installer dans SimHub.bat » (il range les anciens DLL), puis relance SimHub.</div>
%s</div>''' % check('Démarrer quand même les modules (déconseillé : propriétés en double, port USB ouvert deux fois)', False, 12)
    rows = trow(True, 'Button Box', 'Couleurs, animations et bascules des 16 boutons de la button box AVIX (liaison USB directe).', pill('En marche', 'ok')) + '<div class="sep"></div>' + \
        trow(False, 'Brake Coach', 'Coach de freinage : compare ton point de freinage à ta référence et expose des couleurs de LED.', pill('Désactivé', 'n')) + '<div class="sep"></div>' + \
        trow(True, 'LMU Dash Switcher', 'Change automatiquement le dashboard de tes écrans selon la voiture pilotée dans Le Mans Ultimate.',
             pill('En pause : ancien plugin encore installé (C:\\Program Files (x86)\\SimHub\\AvixLmuDashSwitcher.dll est présent)', 'err'))
    return frame('Général', logo + red + card('Modules', "Un module désactivé ne fait rien : pas de port USB ouvert, pas de thread, pas de calcul. Le changement s'applique tout de suite.", rows) + footer())

def buttonbox():
    # geometrie de box.png (876 x 1032, 6 px/mm) reduite a la largeur affichee
    CX = [21, 53, 85, 117]; CY = [136, 104, 72, 40]
    names = ['Contact', 'Démarreur', 'Limiteur', 'DRS', 'TC', 'ABS', 'Essence', 'Drapeaux'] + ['Bouton %d' % i for i in range(9, 17)]
    lit = {0: '#00DC3C', 1: '#00DC3C', 3: '#00DC3C', 8: '#C1C107', 10: '#C1C107', 4: '#FFC800'}
    W = 520.0; k = W / 876.0
    caps = []
    for b in range(16):
        x = (CX[b % 4] + 4) * 6 * k; y = (164 + 4 - CY[b // 4]) * 6 * k; cap = 150 * k
        c = lit.get(b)
        if c:
            caps.append('<div style="position:absolute;left:%.1fpx;top:%.1fpx;width:%.1fpx;height:%.1fpx;border-radius:%.1fpx;background:linear-gradient(135deg,%s,%s);opacity:.9;box-shadow:0 0 %dpx %s"></div>' % (
                x - cap / 2, y - cap / 2, cap, cap, 10 * k, c, c, int(60 * k), c))
        col = 'rgba(15,15,15,.82)' if c else '#5F5F5F'
        caps.append('<div style="position:absolute;left:%.1fpx;top:%.1fpx;width:%.1fpx;text-align:center;font:700 %.1fpx Rajdhani;color:%s;line-height:1">%s</div>' % (
            x - (cap - 14 * k) / 2, y - 16 * k, cap - 14 * k, 26 * k, col, E(names[b])))
        caps.append('<div style="position:absolute;left:%.1fpx;top:%.1fpx;font:700 %.1fpx Rajdhani;color:rgba(60,60,60,.55)">%d</div>' % (x - cap / 2 + 10 * k, y - cap / 2 + 6 * k, 18 * k, b + 1))
        if b == 0:
            caps.append('<div style="position:absolute;left:%.1fpx;top:%.1fpx;width:%.1fpx;height:%.1fpx;border:%.1fpx solid #C1C107;border-radius:%.1fpx"></div>' % (
                x - (cap + 18 * k) / 2, y - (cap + 18 * k) / 2, cap + 18 * k - 2, cap + 18 * k - 2, 7 * k, 16 * k))
    box = '<div style="position:relative;width:%dpx;height:%dpx;margin:6px 0 10px"><img src="box.png" style="width:%dpx;height:%dpx;position:absolute">%s</div>' % (W, 1032 * k, W, 1032 * k, ''.join(caps))
    left = card('Ta button box', "Clique sur un bouton pour le régler. L'image et ta vraie box s'allument en direct.", box,
                '<div class="lab" style="display:block;margin:16px 0 6px">Aperçu sur la box</div>', pills(['En direct', 'Couleurs actives', 'Couleurs repos', 'Animation'], 0))
    pal = ['#C1C107', '#FF0000', '#FF5A00', '#FFC800', '#7DFF00', '#00DC3C', '#00FFC8', '#00C8FF', '#005AFF', '#7A00FF', '#FF00C8', '#FFFFFF', '#202000', '#000000']
    def picker(t, hexc, rgb):
        sw = ''.join('<span style="display:inline-block;width:30px;height:30px;border-radius:5px;border:1px solid #2A2A2A;margin:0 6px 6px 0;background:%s"></span>' % p for p in pal)
        sl = ''.join('<div style="display:flex;align-items:center;margin:2px 0"><span style="width:20px;font:700 13px Rajdhani;color:%s">%s</span><div style="width:280px">%s</div></div>' % (
            cc, n, slider(v / 255.0, '').replace('grid-template-columns:1fr 64px', 'grid-template-columns:1fr 0')) for n, cc, v in zip('RVB', ['#FF5050', '#50DC78', '#5A96FF'], rgb))
        return '<div style="margin-top:6px"><div class="lab" style="display:block;margin:16px 0 6px">%s</div><div style="display:flex;align-items:center"><span style="width:40px;height:40px;border-radius:6px;border:2px solid #2A2A2A;background:%s;margin-right:10px"></span><span class="tb" style="width:96px">%s</span></div><div style="max-width:360px;margin-top:8px">%s</div><div style="margin-top:4px">%s</div></div>' % (E(t), hexc, hexc, sw, sl)
    ed = '<div style="display:flex;align-items:center"><span style="background:#C1C107;border-radius:4px;padding:2px 10px;color:#000" class="title"><span style="font-size:22px">01</span></span><span class="title" style="font-size:22px;margin-left:12px">Bouton</span></div>' + \
        '<div class="lab" style="display:block;margin:16px 0 6px">Nom</div>' + tb('Contact', 360) + \
        '<div class="lab" style="display:block;margin:16px 0 6px">Fonction</div>' + combo('Contact', 360) + \
        picker('Couleur active', '#00DC3C', (0, 220, 60)) + picker('Couleur repos', '#FF0000', (255, 0, 0)) + \
        '<div style="margin-top:18px">%s</div>' % btn('Appliquer ces couleurs à tous')
    right = '<div class="card">%s</div>' % ed
    co = '<div style="display:flex;align-items:center">%s<span class="cb2" style="width:96px;margin-left:10px">COM5</span><span class="btn" style="margin-left:8px">Reconnecter</span></div>' % pill('Connectée sur COM5 (AVIXBB v2)', 'ok')
    anim = card('Animations', 'Jouées quand aucun jeu ne tourne. Clique sur une animation pour la voir sur la box.',
                pills(['Éteint', 'Couleurs repos', 'Arc-en-ciel', 'Cycle couleurs', 'Respiration', 'Vague', 'Chenillard', 'Scintillement'], 2),
                '<div style="display:grid;grid-template-columns:1fr 24px 1fr;margin-top:14px"><div>%s%s%s%s</div><div></div><div>%s</div></div>' % (
                    field('Vitesse', slider(0.29, '× 1.0', 260), 110), field('Luminosité', slider(0.74, '75 %', 260), 110),
                    check("Intro au lancement d'une session (balayage de bas en haut)", True, 12), check("En jeu, les boutons sans fonction continuent l'animation", False, 6),
                    picker('Couleur (respiration, vague, chenillard, scintillement, intro)', '#C1C107', (193, 193, 7)).replace('margin-top:6px', 'margin-top:-10px')))
    reg = card('Réglages', None, field('Seuil essence basse (%)', tb('10', 80), 200))
    return frame('Button Box', page_header('BUTTON ', 'BOX', '', 'v1.4', 'Clique sur un bouton de ta box pour le régler.', co)
                 + cols(left, right, w='11fr 9fr') + anim + reg + footer())

def brakecoach():
    leds = ['#00FF00', '#33EE00', '#66DD00', '#99CC00', '#BBB000', '#DD9800', '#FF8000', '#000000', '#000000', '#000000']
    bar = '<div style="display:flex;margin:4px 0">%s</div>' % ''.join('<span style="width:34px;height:34px;border-radius:17px;border:1.5px solid #2A2A2A;margin-right:8px;background:%s"></span>' % c for c in leds)
    en = card(None, None, trow(True, 'Activer le coach', 'Allume la barre avant chaque point de freinage de ta référence.'),
              '<div class="body muted" style="font-size:12px;margin:6px 0 0 58px">Couleurs des 10 LED : AvixBrakeCoach.Led01Color … Led10Color (et AviX.BrakeCoach.Led01Color … selon le réglage de l\'onglet Général).</div>')
    reg = card('Réglages', 'Validés quand tu quittes la case.', field('Seuil de freinage (%)', tb('10', 90)), field("Fenêtre d'anticipation (s)", tb('1.5', 90)),
               field('Tolérance (± m)', tb('5', 90)), field('Durée du rouge au point (s)', tb('0.3', 90)), field('Durée du flash de retour (s)', tb('0.4', 90)),
               check("N'enregistrer que les tours valides", True, 10))
    colc = card('Couleurs', 'Clique sur le témoin pour le nuancier, ou tape #RRGGBB.', *[field(l, colorf(c), 200) for l, c in [
        ('Barre : début du dégradé', '#00FF00'), ('Barre : fin du dégradé', '#FF8000'), ('Point de freinage', '#FF0000'),
        ('Flash : trop tôt', '#0000FF'), ('Flash : bon', '#00FF00'), ('Flash : trop tard', '#FF0000')]])
    ref = card('Référence', 'Ton meilleur tour propre sert de référence ; elle se crée toute seule.',
               '<div style="font:700 15px Rajdhani">État : Approche du point 4</div>',
               '<div class="body muted" style="margin-top:6px">Référence chargée : oui · 11 points de freinage · tour de référence 92.418 s<br>Dernier résultat : bon (+1.8 m)</div>',
               btnrow(btn('Réinitialiser la référence'), btn('Importer…'), btn('Exporter…')))
    return frame('Brake Coach', page_header('BRAKE ', 'COACH', '', None, 'Compare ton point de freinage à celui de ta meilleure référence, sur 10 LED.', pill('Approche du point 4', 'ok'))
                 + en + card('Aperçu de la barre', 'En direct, comme sur tes LED.', bar) + cols(reg, colc) + ref + footer())

def trackmap_svg():
    # illustration (pas le vrai rendu de PreviewRenderer) : circuit 64 x 64 agrandi x4
    import math
    px = []
    pts = []
    for i in range(240):
        t = i / 240.0 * 2 * math.pi
        x = 32 + 22 * math.cos(t) + 6 * math.cos(3 * t)
        y = 32 + 16 * math.sin(t) - 5 * math.sin(2 * t)
        pts.append((int(round(x)), int(round(y))))
    seen = set()
    for (x, y) in pts:
        if (x, y) in seen: continue
        seen.add((x, y))
        px.append('<rect x="%d" y="%d" width="4" height="4" fill="#464A5A"/>' % (x * 4, y * 4))
    def car(i, c, s=2):
        x, y = pts[i]; return '<rect x="%d" y="%d" width="%d" height="%d" fill="%s"/>' % ((x - s // 2) * 4, (y - s // 2) * 4, s * 4, s * 4, c)
    px += [car(30, '#78C8FF'), car(70, '#FF8214'), car(110, '#3C6EFF'), car(150, '#FF8214'), car(190, '#30D070'), car(95, '#FF00C8'), car(60, '#C1C107', 3)]
    px.append('<text x="4" y="252" fill="#C1C107" font-family="Rajdhani" font-weight="700" font-size="16">L12</text>')
    px.append('<text x="200" y="20" fill="#FFFFFF" font-family="Rajdhani" font-weight="700" font-size="16">P3</text>')
    return '<svg width="256" height="256" style="display:block;background:#000">%s</svg>' % ''.join(px)

def trackmap():
    cn = card('Connexion', None, field('Mode', combo('Automatique (Wi-Fi, découverte)', 260), 190), field("Adresse IP de l'écran", tb('', 160), 190),
              field('Port COM', '<span class="cb2" style="width:160px">COM7</span><span class="btn" style="margin-left:8px">Actualiser</span>', 190),
              btnrow(btn("Tester (fait clignoter l'écran)", True)),
              '<div style="margin-top:8px">État : recherche de l\'écran sur le réseau…</div>', '<div class="muted">Dernier test : aucun</div>')
    pv = card('Aperçu', "Comme sur l'écran, en direct.", '<div style="width:272px;height:272px;padding:8px;background:#000;border:1px solid #2A2A2A;border-radius:10px">%s</div>' % trackmap_svg(),
              '<div class="muted" style="margin-top:8px;font-size:12px">(illustration de la maquette, pas le rendu réel)</div>')
    af = card('Affichage', None, field('Luminosité maximale (%)', tb('60', 80), 190), field('Veille (sans jeu)', combo('Horloge', 180), 190),
              check('Afficher le compteur de tours (en bas à gauche)', True, 6), check('Drapeau jaune : allumer tous les secteurs (sinon : le secteur où je me trouve)', False))
    rv = card('Classement et rival', 'Le rival est le carré magenta qui clignote.', field('Position affichée', combo('Général (toutes classes)', 260), 190),
              field('Choix du rival', combo('Voiture devant moi, dans ma classe', 260), 190), field('Numéro de voiture', tb('', 80), 190))
    cc = ['#78C8FF', '#3C6EFF', '#FF8214', '#FFD000', '#30D070', '#A0A0A0', '#C060FF', '#FFFFFF']
    nm = ['Classe 0 (Hypercar)', 'Classe 1 (LMP2)', 'Classe 2 (LMGT3 / GT3)', 'Classe 3 (GTE)', 'Classe 4 (GT4)', 'Classe 5 (autre)', 'Classe 6', 'Classe 7']
    c1 = [field('Pilote', colorf('#C1C107'), 170), field('Rival', colorf('#FF00C8'), 170), field('Tracé', colorf('#464A5A'), 170)] + [field(nm[i], colorf(cc[i]), 170) for i in range(3)]
    c2 = [field(nm[i], colorf(cc[i]), 170) for i in range(3, 8)]
    colors = card('Couleurs', 'Clique sur le témoin pour le nuancier, ou tape #RRGGBB.', cols(''.join(c1), ''.join(c2)))
    tr = card('Tracé du circuit', None, '<div style="font:700 15px Rajdhani">Circuit : LMU · Le Mans (24h) - tracé chargé</div>',
              '<div class="muted" style="margin-top:4px">412 points · secteurs 0.31 / 0.67 · rotation 0° · envoyé à l\'écran</div>',
              check('Apprendre automatiquement le tracé quand il manque', True, 6),
              btnrow(btn('Réapprendre'), btn("Annuler l'apprentissage"), btn('Rotation 90°'), btn('Miroir')),
              btnrow(btn('Importer…'), btn('Exporter…'), btn('Supprimer ce tracé')))
    rows = [('hyper', '0', 'HYP'), ('lmdh', '0', 'HYP'), ('lmh', '0', 'HYP'), ('lmp2', '1', 'LMP2'), ('lmgt3', '2', 'GT3'), ('gt3', '2', 'GT3')]
    ct = '<div style="display:flex;margin-bottom:4px"><span class="lab" style="width:158px">Nom dans le jeu</span><span class="lab" style="width:48px">Index</span><span class="lab" style="width:68px">Libellé</span></div>' + \
        ''.join('<div style="display:flex;align-items:center;margin:2px 0">%s<span style="width:8px"></span>%s<span style="width:8px"></span>%s<span class="btn" style="margin-left:8px;padding:4px 12px">Supprimer</span></div>' % (
            tb(a, 150, False), tb(b, 40, False), tb(c, 60, False)) for a, b, c in rows) + '<div class="muted">…</div>' + btnrow(btn('Ajouter une ligne'), btn('Valeurs par défaut'))
    tab = card('Table des classes', 'Le nom de classe donné par le jeu est comparé (sans majuscules, par morceau de texte) à la colonne de gauche ; la première ligne qui correspond gagne. Index = numéro de couleur 0 à 7 ci-dessus. Libellé = 4 caractères maximum affichés sur l\'écran.', ct)
    return frame('Track Map', page_header('TRACK ', 'MAP', '', None, "Écran LED 64 × 64 : le circuit, ta voiture, ton rival et les autres. Le tracé s'apprend tout seul sur un tour propre.", pill("Recherche de l'écran…", 'warn'))
                 + cols(cn, pv, w='1.25fr 1fr') + cols(af, rv) + colors + tr + tab + footer())

def kit_title(t):
    return '<div class="title" style="font-size:26px;margin-bottom:8px"><span class="acc">AVIX </span>%s</div>' % E(t.upper())
def krow(label, ctrl, w=250): return '<div style="display:flex;align-items:center;margin:4px 0"><span class="lab" style="width:%dpx;margin-right:12px">%s</span>%s</div>' % (w, E(label), ctrl)
def kcard(t, *inner): return card(t, None, *inner)

def wind():
    def bar(w): return '<span style="display:inline-block;height:14px;width:%dpx;background:#C1C107"></span>' % w
    def chans(l, g=True, d=True): return krow(l, check('G', g, 0) + check('D', d, 0).replace('<div class="chk"', '<div class="chk" style="display:inline-flex;margin-left:14px"', 1), 250)
    def hint(t): return '<div class="body muted" style="margin:2px 0 6px">%s</div>' % E(t)
    def gauge(v, lo, hi, unit, shown=None):
        f = max(0.0, min(1.0, (v - lo) / float(hi - lo))); W = 260
        u = (' ' + unit) if unit else ''
        return ('<span style="display:inline-flex;align-items:flex-start"><span style="position:relative;display:inline-block;width:%dpx;height:36px">'
                '<span style="position:absolute;left:9px;top:9px;width:%dpx;height:6px;border-radius:3px;background:#2E2E2E"></span>'
                '<span style="position:absolute;left:9px;top:9px;width:%dpx;height:6px;border-radius:3px;background:#C1C107"></span>'
                '<span style="position:absolute;left:%dpx;top:3px;width:12px;height:12px;border-radius:9px;background:#C1C107;border:3px solid #0A0A0A"></span>'
                '<span style="position:absolute;left:9px;top:20px;font-size:10px;color:#777">%s%s</span>'
                '<span style="position:absolute;right:9px;top:20px;font-size:10px;color:#777">%s%s</span></span>'
                '%s<span class="body muted" style="margin:3px 0 0 6px">%s</span></span>') % (W + 18, W, f * W, f * W, Fm(lo), u, Fm(hi), u, tb(shown if shown is not None else Fm(v), 64, False).replace('style="', 'style="margin-left:10px;', 1), unit)
    st = kcard('État', check('Vent activé', True),
               '<div style="display:flex;gap:18px">%s%s</div>' % (check('Ventilo G (gauche)', True), check('Ventilo D (droite)', True)),
               body('Sortie : série - connecté sur COM4 (AVIXWIND,2)', False),
               '<div style="margin-top:6px">%s%s</div>' % (krow('G (gauche)', bar(186), 90), krow('D (droite)', bar(168), 90)),
               body('G 62 %   D 56 %   (vent vitesse 59 %)', False))
    cn = kcard('Sortie', krow('Mode', combo('Série : Arduino AVIX Wind', 280)), krow('Port COM (vide = automatique)', tb('', 90, False)),
               krow('Douceur des changements', gauge(0.5, 0, 5, 's')), hint('Temps pour passer de 0 à 100 %. 0 = réaction immédiate.'),
               '<div style="margin-top:8px">%s</div>' % btn('Reconnecter'))
    ir = kcard('Vent au repos (hors course)', hint('Dans les menus, au garage ou en pause : un petit souffle fixe. 0 % = ventilos arrêtés.'),
               check('Activer le vent au repos', True), krow('Puissance au repos', gauge(10, 0, 100, '%')), chans('Ventilos utilisés'))
    sv = kcard('Vent basé sur la vitesse', hint('Plus tu roules vite, plus ça souffle : « minimum » dès que la voiture roule, « maximum » à la vitesse max de la voiture.'),
               check('Activer le vent basé sur la vitesse', True), krow('Puissance minimum', gauge(0, 0, 100, '%')), krow('Puissance maximum', gauge(68, 0, 100, '%')),
               krow('Vitesse max de la voiture', combo('Automatique (mesurée en roulant)', 260)), krow('Vitesse max de départ', gauge(264, 50, 450, 'km/h')),
               hint('Le plugin retient la vitesse la plus haute atteinte avec chaque voiture (jamais en dessous de cette valeur).'),
               body('Mesurée avec cette voiture : 231 km/h  ·  utilisée : 264 km/h', False), '<div style="margin-top:8px">%s</div>' % btn('Oublier la vitesse mesurée de cette voiture'),
               check("Mode cockpit : souffler le minimum dès que le moteur tourne, même à l'arrêt", False), chans('Ventilos utilisés'), check('Pas de vent aux stands', False))
    bd = kcard('Vent en virage (gauche / droite)', hint("En virage, le ventilo extérieur souffle plus et l'intérieur moins, comme le vent ressenti dans une vraie voiture. À 100 %, un côté double et l'autre s'arrête dans les virages les plus forts."),
               check('Activer le vent en virage', True), krow('Intensité', gauge(100, 0, 100, '%')), check('Inverser gauche / droite (si le vent part du mauvais côté)', False),
               body('Réglages avancés', False), krow('Détection du virage', combo('Automatique', 220)), krow('Unité du G latéral du jeu', combo('G', 220)),
               krow('Effet maximal à partir de', gauge(1.5, 0.2, 4, 'G')), krow("ou d'un lacet de", gauge(40, 5, 120, '°/s')), krow('Ignorer les petits virages', gauge(8, 0, 50, '%')))
    fo = kcard('Vent forcé', hint('Souffle fixe sur les ventilos cochés, quelle que soit la vitesse. Se met aussi en marche avec un bouton (action AviX.Wind.ToggleForce).'),
               check('Activer le vent forcé', False), krow('Puissance', gauge(50, 0, 100, '%')), chans('Ventilos forcés', False, False))
    pts = [(0, 0), (20, 35), (40, 47), (60, 55), (80, 72), (100, 100)]
    ML, MT, PW, PH = 44, 24, 380, 240
    cx = lambda x: ML + x / 100.0 * PW; cy = lambda y: MT + PH - y / 100.0 * PH
    import math
    def ev(x):
        for i in range(len(pts) - 1):
            (x0, y0), (x1, y1) = pts[i], pts[i + 1]
            if x <= x1:
                t = (x - x0) / float(x1 - x0); t = t * t * (3 - 2 * t) if 0 else t
                return y0 + (y1 - y0) * t
        return pts[-1][1]
    grid = ''.join('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="#2A2A2A"/><line x1="%g" y1="%g" x2="%g" y2="%g" stroke="#2A2A2A"/>'
                   '<text x="%g" y="%g" fill="#777" font-size="10" text-anchor="middle">%d</text><text x="%g" y="%g" fill="#777" font-size="10" text-anchor="end">%d</text>'
                   % (cx(v), MT, cx(v), MT + PH, ML, cy(v), ML + PW, cy(v), cx(v), MT + PH + 13, v, ML - 6, cy(v) + 4, v) for v in (0, 25, 50, 75, 100))
    curve = ' '.join('%g,%g' % (cx(x), cy(ev(x))) for x in range(0, 101))
    dots = ''.join('<circle cx="%g" cy="%g" r="%d" fill="%s" stroke="#0A0A0A" stroke-width="2"/>' % (cx(x), cy(y), 9 if (x, y) == (40, 47) else 7, '#C1C107' if (x, y) == (40, 47) else '#F2F2F2') for x, y in pts)
    svg = ('<svg width="%d" height="%d" style="margin-top:8px;font-family:DM Sans,sans-serif"><rect x="%d" y="%d" width="%d" height="%d" fill="#101010"/>%s'
           '<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="#3A3A3A"/><polyline fill="none" stroke="#C1C107" stroke-width="3" points="%s"/>%s'
           '<circle cx="%g" cy="%g" r="6" fill="#00DC3C"/><text x="%g" y="%g" fill="#777" font-size="10" text-anchor="middle">Puissance voulue (%%)  →</text>'
           '<text x="%g" y="%g" fill="#777" font-size="10">Puissance envoyée (%%)</text></svg>') % (
        ML + PW + 14, MT + PH + 34, ML, MT, PW, PH, grid, cx(0), cy(0), cx(100), cy(100), curve, dots, cx(65), cy(ev(65)), ML + PW / 2, MT + PH + 28, 4, 12)
    co = kcard('Correction de vitesse des ventilos', hint("Un ventilo PC n'est pas linéaire : à 20 % il souffle souvent déjà fort. Cette courbe transforme la puissance voulue (en bas) en puissance réellement envoyée (à gauche). Le point vert montre la valeur en direct."),
               check('Utiliser la courbe de correction', True), '<div style="display:flex;gap:30px">%s%s</div>' % (check('Pour le vent basé sur la vitesse', True), check('Pour le vent au repos', True)),
               svg, body('Point : puissance voulue 40 %  →  envoyée 47 %   (clic droit : supprimer)', False),
               '<div style="margin-top:8px">%s</div>' % btn('Revenir à la courbe par défaut'))
    return frame('Wind', kit_title('Wind') + body("Ventilation qui suit le jeu, comme SimHub ShakeIt Wind : 2 ventilos PC 4 fils (G sur D9, D sur D10) pilotés par l'Arduino AVIX Wind. Glisse les jauges pour régler, les changements s'appliquent tout de suite.")
                 + '<div class="bar" style="margin:8px 0 20px"></div>' + st + cn + ir + sv + bd + fo + co)

def Fm(v):
    s = ('%.3f' % v).rstrip('0').rstrip('.')
    return s

def dashleds():
    top = ['#00DC3C'] * 6 + ['#FFC800'] * 5 + ['#FF0000'] * 3 + ['#1C1C1C'] * 2
    side = ['#FFD000'] * 8
    def dot(c): return '<span style="display:inline-block;width:16px;height:16px;border-radius:8px;margin:2px;background:%s"></span>' % c
    prev = '<div style="margin-top:6px"><div style="margin-left:26px">%s</div><div style="display:flex"><div style="display:flex;flex-direction:column">%s</div><div style="width:316px"></div><div style="display:flex;flex-direction:column">%s</div></div></div>' % (
        ''.join(dot(c) for c in top), ''.join(dot(c) for c in side), ''.join(dot(c) for c in side))
    ap = kcard('Aperçu en direct', check('LED activées', True), prev, body('Phase : Course   Shift : 86 %   (drapeau jaune)   LED : 32', False), '<div style="margin-top:8px">%s</div>' % btn("Tester l'animation de démarrage"))
    pr = kcard('Dashboard (nombre et ordre des LED)', krow('Preset', combo('Bandeau 32 LED (8 + 16 + 8) - 32 LED', 300), 100),
               body('Les presets marqués "à vérifier" sont des valeurs de départ : si ton dash a un autre nombre de LED, choisis "Personnalisé" (il reprend le dernier preset choisi) et corrige les tronçons. Ordre des tronçons = ordre de câblage ; "inversé" si le câblage va à l\'envers (gauche : bas→haut, haut : gauche→droite, droite : haut→bas).'))
    def crow(l, c): return krow(l, tb(c, 80, False) + '<span style="display:inline-block;width:22px;height:22px;margin-left:8px;background:%s;vertical-align:middle"></span>' % c)
    gl = kcard('Luminosité', krow('Luminosité globale (%)', tb('80', 70, False)), krow('Au repos (jeu arrêté / menu / pause)', combo('Respiration douce', 200)),
               krow('Luminosité au repos (%)', tb('20', 70, False)), crow('Couleur au repos', '#C1C107'))
    sh = kcard('Shift-lights (LED du haut)', check('Activé'), krow('Première LED à (% du régime)', tb('75', 70, False)), krow('Toutes allumées à (%)', tb('96', 70, False)),
               krow('Clignotement à partir de (%)', tb('98', 70, False)), krow('Fréquence de clignotement (max 3 Hz)', tb('3', 70, False)),
               check('Du bord vers le centre (sinon gauche → droite)', False), check('Référence = ligne rouge du jeu si disponible (sinon régime max)'),
               krow('Tr/min = 100 % par rapport (ex 1=6500;2=7000)', tb('', 200, False)), crow('Couleur du bas de la barre', '#00DC3C'), crow('Couleur du milieu', '#FFC800'),
               crow('Couleur du haut', '#FF0000'), crow('Couleur du clignotement', '#005AFF'))
    br = kcard('Brancher dans SimHub (éditeur de LED)', body('Méthode : un effet "couleur fixe" de 1 LED par LED physique, dont la couleur est liée à la formule ci-dessous (LED 1 → Led01Color, LED 2 → Led02Color...). Détail, alternative par phases et points à vérifier : INTEGRATION_WIND_DASHLEDS.md.'),
               '<div class="tb" style="width:100%;height:120px;margin-top:4px;white-space:pre;font-size:12px;overflow:hidden">// Formule JavaScript (case "utiliser javascript" cochée) pour la LED n :\nreturn $prop(\'AviX.DashLeds.Led01Color\');\n// Formule NCalc (sans JavaScript) :\n[AviX.DashLeds.Led01Color]\n\n// Liste des 32 propriétés (une par LED physique) :\nAviX.DashLeds.Led01Color</div>')
    return frame('LED Dash', kit_title('LED Dash') + body("Calcule la couleur de chaque LED du dash. Branche ensuite ces couleurs dans l'éditeur de LED de SimHub (voir plus bas et INTEGRATION_WIND_DASHLEDS.md).")
                 + '<div class="bar" style="margin:8px 0 20px"></div>' + ap + pr + gl + sh + '<div class="card" style="color:#5A5A5A;text-align:center;font:700 12px Rajdhani">… LIMITEUR DE STAND · DRAPEAUX · ALERTE CARBURANT · ANIMATION DE DÉMARRAGE (MÊME PRÉSENTATION) …</div>' + br)

def lmu():
    en = card(None, None, trow(True, 'Changement automatique', "Quand c'est activé, le plugin choisit le dashboard de la voiture que tu pilotes dans LMU."))
    rows = [('Dashboard choisi', '<span class="title acc" style="font-size:15px">LMGT3 Lexus RC F GT3</span>'), ('Règle utilisée', '#21 GT3 — ID/équipe contient "AKKODIS"'),
            ('Modèle détecté (LMU)', 'Lexus RC F LMGT3'), ('Classe', 'GT3'), ('Équipe / livrée', 'Akkodis ASP Team 2026'), ('ID voiture (SimHub)', 'GT3_Akkodis ASP Team 2026_78'),
            ('Fichier véhicule', 'LEXUS_RCF_GT3_78.VEH'), ('État', '→ LMGT3 Lexus RC F GT3  (dans « AVIX LMU Auto »)')]
    g = '<div style="display:grid;grid-template-columns:170px 1fr;row-gap:0">%s</div>' % ''.join('<span class="lab" style="padding:5px 12px 5px 0">%s</span><span style="font-weight:600;padding:5px 0">%s</span>' % (E(a), b if '<' in b else E(b)) for a, b in rows)
    car = card('Voiture actuelle', None, g, '<div style="display:flex;flex-wrap:wrap;align-items:center;margin-top:12px"><span class="cb2" style="width:260px;margin-right:8px">LMGT3 Lexus RC F GT3</span>%s%s</div>' % (btn('Utiliser ce dash pour cette voiture', True), btn('Réappliquer maintenant')),
               body('Astuce : si une voiture tombe sur le mauvais dash, choisis le bon dans la liste puis clique sur le bouton jaune : une règle est ajoutée en haut de la liste avec le modèle détecté.'))
    ms = card('Dashboard unique « AVIX LMU Auto »', None,
              body("« AVIX LMU Auto » contient toutes tes voitures : mets-le sur tous tes écrans, il affiche tout seul le dash de la voiture pilotée. Tactile VoCore : moitié GAUCHE de l'écran = page précédente, moitié DROITE = page suivante."),
              check('Utiliser le dashboard unique (recommandé)', True, 8), field("Format de l'écran", combo('VoCore 7,85"  —  1280 × 400', 260), 150),
              check("Remplir tout l'écran : écarter les blocs au lieu de laisser des bandes noires (rien n'est déformé)", True),
              btnrow(btn('Mettre « AVIX LMU Auto » sur mes écrans + activer le tactile', True), btn('Regénérer le dashboard unique')),
              '<div class="body" style="margin-top:8px">Dashboard « AVIX LMU Auto » : 27 voitures intégrées, introuvables : Glickenhaus, Vanwall 680</div>')
    rules = [(True, 'HYPER', '499P, Ferrari', 'AF Corse, Ferrari', 'Ferrari 499P - V2.0'), (True, 'HYPER', 'GR010, Toyota', 'Toyota', 'Toyota GR010 Hybrid'),
             (True, 'HYPER', '963, Porsche', 'Penske, Proton, Porsche', 'HY Porsche 963 LMDh'), (True, 'HYPER', 'M Hybrid, BMWMH, BMW', 'BMW, WRT', 'HY BMW Hybrid V8 new version'),
             (True, 'GT3', 'M4, BMW', 'WRT, BMW', 'LMGT3 BMW M4'), (True, 'GT3', 'RC F, RCF, Lexus', 'Akkodis, ASP, Lexus', 'LMGT3 Lexus RC F GT3'),
             (True, 'LMP2', '', '', 'LMP2 LMU')]
    def cbx(on): return '<span class="chk" style="margin:0"><span class="bx%s"></span></span>' % (' on' if on else '')
    tr = ''.join('<tr%s><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td><span class="cb2" style="width:100%%;height:26px;border:none;background:transparent;padding:0">%s</span></td></tr>' % (
        ' class="sel"' if i == 5 else '', cbx(a), b, E(c), E(d), E(e)) for i, (a, b, c, d, e) in enumerate(rules))
    dg = '<table class="dg"><tr><th style="width:52px">Actif</th><th style="width:70px">Classe</th><th>Mots-clés modèle</th><th>Mots-clés équipe (secours)</th><th style="width:30%%">Dashboard</th></tr>%s</table>' % tr
    rl = card('Règles voiture → dashboard', "Lues de haut en bas, la première qui correspond gagne. « Mots-clés modèle » sont cherchés dans le modèle détecté (le plus fiable) ; « Mots-clés équipe » servent de secours dans l'ID / le nom d'équipe. Une règle sans mot-clé = toutes les voitures de la classe. Sépare les mots-clés par des virgules.",
              dg, btnrow(btn('Ajouter'), btn('Supprimer'), btn('▲ Monter'), btn('▼ Descendre'), btn('Remettre les règles par défaut')),
              '<div style="margin-top:12px">%s</div>' % field('Si aucune règle ne correspond', combo('', 300), 230, 'Vide = garder le dash actuel.'))
    dev = card('Écrans', 'Écrans que le plugin a le droit de piloter :', check('VOCORE M-PRO 7.85" – écran 1   (dash actuel : AVIX LMU Auto)', True, 1), check('Écran USB secondaire   (dash actuel : AVIX LMU Auto)', True, 1),
               btnrow(btn('Actualiser la liste'), btn('Supprimer les assignations créées par le plugin')),
               check("Ne pas écraser les assignations « par voiture » que j'ai faites à la main", True, 10))
    fo = card('Polices & dashboards', "Les polices de tes dashboards (+ Roboto et Cascadia Code) sont copiées dans SimHub\\DashFonts et installées dans Windows pour ton compte (pas besoin d'admin).",
              btnrow(btn('Installer polices + dashboards', True), btn('Réinstaller les dashboards (écrase)'), btn('Vérifier les polices')),
              '<div class="body" style="margin-top:8px">Polices : 0 copiées dans SimHub\\DashFonts, 0 installées dans Windows, 24 déjà présentes.<br>Dashboards : 0 installés, 0 déjà présents (conservés).</div>',
              check('Au démarrage de SimHub, installer automatiquement ce qui manque', True, 8), check('Installer aussi les polices dans Windows', True))
    adv = card('Avancé', "Propriétés d'autres plugins utilisées aussi pour reconnaître le modèle (une par ligne) :",
               '<div class="tb" style="width:100%;min-height:52px;white-space:pre">LMU_NeoRedPlugin.VehicleInfos.Name\nLMU_NeoRedPlugin.VehicleInfos.Manufacturer</div>',
               '<div class="body muted" style="margin-top:10px">Propriétés exposées par le plugin : AvixLmuDashPlugin.VehicleModel, .Dashboard, .CarClass, .Status… Action mappable : AvixLmuDashPlugin.ReapplyDashboard.</div>')
    return frame('LMU Dash Switcher', page_header('LMU ', 'DASH', ' SWITCHER', 'v1.4.0', 'Le bon dashboard pour chaque voiture de Le Mans Ultimate, sur tous tes écrans.', pill('→ LMGT3 Lexus RC F GT3  (dans « AVIX LMU Auto »)', 'ok'))
                 + en + cols(car, ms) + rl + cols(dev, fo) + adv + footer())

PAGES = [('1_general', general), ('1b_general_ancien_plugin', general_legacy), ('2_button_box', buttonbox), ('3_brake_coach', brakecoach), ('4_track_map', trackmap),
         ('5_wind', wind), ('6_led_dash', dashleds), ('7_lmu_dash_switcher', lmu)]

if __name__ == '__main__':
    for name, fn in PAGES:
        with open(os.path.join(HERE, name + '.html'), 'w', encoding='utf-8') as f: f.write(fn())
    print('\n'.join(n for n, _ in PAGES))
