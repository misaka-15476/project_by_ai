import { build } from 'esbuild';
import { readFile, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const root = new URL('../', import.meta.url);
const output = new URL('CHRONO-ECHO_离线单文件版.html', root);
const [template, css, bundle] = await Promise.all([
  readFile(new URL('index.html', root), 'utf8'),
  readFile(new URL('src/styles/main.css', root), 'utf8'),
  build({
    absWorkingDir: fileURLToPath(root),
    entryPoints: ['src/main.ts'],
    bundle: true, format: 'iife', platform: 'browser',
    target: 'es2022', write: false, minify: true,
  }),
]);
const js = bundle.outputFiles[0].text;
const html = template
  .replace('<link rel="stylesheet" href="/src/styles/main.css" />', () => '<style>' + css + '</style>')
  .replace('<script type="module" src="/src/main.ts"></script>', () => '<script>' + js + '</script>');
if (!html.includes('<style>') || !html.includes('<script>') ||
    /<script\b[^>]*\b(src|type)\s*=|<link\b|innerHTML|\beval\s*\(/i.test(html) ||
    /<\/script/i.test(js) || /<\/style|@import|url\s*\(/i.test(css)) {
  throw new Error('Standalone integrity check failed');
}
await writeFile(output, html);
console.log(fileURLToPath(output), Buffer.byteLength(html), 'bytes · inline CSS + IIFE');
