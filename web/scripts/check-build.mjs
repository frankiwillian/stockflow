// The public test users cannot reach production, and the security policy cannot disappear.
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const folder = 'dist/stockflow-web/browser';
const problems = [];

for (const file of readdirSync(folder, { recursive: true })) {
  if (
    /\.(js|html|map)$/.test(file) &&
    readFileSync(join(folder, file), 'utf8').includes('StockFlow-demo')
  ) {
    problems.push(`${file} has the password of the test users.`);
  }
}

const page = readFileSync(join(folder, 'index.html'), 'utf8');
if (!page.includes("script-src 'self';")) {
  problems.push('index.html has no Content-Security-Policy for scripts.');
}
if (/<script(?![^>]*\ssrc=)/.test(page) || /\son\w+=/.test(page)) {
  problems.push('index.html has an inline script, which the policy blocks.');
}

if (problems.length) {
  console.error(problems.join('\n'));
  process.exit(1);
}
console.log('The build has no test users and keeps the security policy.');
