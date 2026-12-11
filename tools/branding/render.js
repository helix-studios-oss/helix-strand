// Render SVG files to PNG with the preinstalled Chromium.
// Usage: node render.js jobs.json   where jobs = [{svg, png, width, height, background?}]
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

(async () => {
  const jobs = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  for (const job of jobs) {
    const svg = fs.readFileSync(job.svg, 'utf8');
    await page.setViewportSize({ width: job.width, height: job.height });
    const bg = job.background || 'transparent';
    await page.setContent(`<!DOCTYPE html><html><head><style>html,body{margin:0;padding:0;background:${bg};overflow:hidden}svg{display:block;width:${job.width}px;height:${job.height}px}</style></head><body>${svg}</body></html>`);
    await page.evaluate(() => document.fonts.ready);
    fs.mkdirSync(path.dirname(job.png), { recursive: true });
    await page.screenshot({ path: job.png, omitBackground: bg === 'transparent', clip: { x: 0, y: 0, width: job.width, height: job.height } });
  }
  await browser.close();
})();
