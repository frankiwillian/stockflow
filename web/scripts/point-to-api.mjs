// Points the build of the public demonstration (`ng build --configuration azure`) to the Api (ADR 0015).
// Usage: node scripts/point-to-api.mjs https://stockflow-api.example.azurecontainerapps.io
import { copyFileSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const folder = 'dist/stockflow-web/browser';
const mark = '__STOCKFLOW_API_URL__';

function fail(message) {
  console.error(message);
  process.exit(1);
}

const address = process.argv[2] ?? '';
let api;
try {
  api = new URL(address);
} catch {
  fail(`Give the address of the Api, such as https://api.example. Got "${address}".`);
}
if (api.protocol !== 'https:' || api.origin !== address.replace(/\/$/, '')) {
  fail(`The address of the Api must be https, with no path: "${address}".`);
}

// The names of the files keep the hash of the build, made before the address. So the panel keeps them for a day only
// (staticwebapp.config.json): if the Api changes address, the browsers that kept the old files catch up the next day.
let marks = 0;
for (const file of readdirSync(folder, { recursive: true })) {
  if (!file.endsWith('.js')) continue;
  const path = join(folder, file);
  const code = readFileSync(path, 'utf8');
  if (code.includes(mark)) {
    marks++;
    writeFileSync(path, code.replaceAll(mark, api.origin));
  }
}
if (marks === 0) {
  fail(`No file has ${mark}: build it with --configuration azure.`);
}

// The policy of the page lets it call only its own domain. The Api of the demonstration is on another one.
const pagePath = join(folder, 'index.html');
const page = readFileSync(pagePath, 'utf8');
const withApi = page.replace(
  "default-src 'self';",
  `default-src 'self'; connect-src 'self' ${api.origin};`,
);
if (withApi === page) {
  fail('index.html has no Content-Security-Policy to change.');
}
writeFileSync(pagePath, withApi);

// Headers that a meta tag cannot send, the fallback of the routes and the cache (Static Web Apps).
copyFileSync('azure/staticwebapp.config.json', join(folder, 'staticwebapp.config.json'));

console.log(`The panel calls the Api at ${api.origin}.`);
