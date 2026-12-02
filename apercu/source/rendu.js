// Rendu PNG des maquettes HTML (Playwright / Chromium). Usage : node rendu.js
const { chromium } = require('playwright');
const path = require('path'); const fs = require('fs');
(async () => {
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: 1480, height: 900 }, deviceScaleFactor: 1 });
  const dir = __dirname;
  for (const f of fs.readdirSync(dir).filter(f => f.endsWith('.html')).sort()) {
    await p.goto('file://' + path.join(dir, f));
    await p.evaluate(() => document.fonts.ready);
    await p.waitForTimeout(150);
    await p.screenshot({ path: path.join(dir, '..', f.replace('.html', '.png')), fullPage: true });
    console.log('apercu/' + f.replace('.html', '.png'));
  }
  await b.close();
})();
