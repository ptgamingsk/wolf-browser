// CI-only transport bridge. Inputs are synthetic data via stdin, not command line secrets.
import { readFileSync } from 'node:fs';
import { exchangeBookmarks } from './shared-folder.mjs';
const request = JSON.parse(readFileSync(0,'utf8'));
const result = await exchangeBookmarks(request);
process.stdout.write(JSON.stringify(result));
