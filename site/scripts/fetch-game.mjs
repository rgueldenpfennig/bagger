// Fetches the latest GitHub Release of the game for the website build, without any npm dependency:
//   - unpacks its asset bagger-web-vX.Y.Z.zip unmodified into public/play/ (served at /bagger/play/);
//   - writes src/data/release.json (version, date, release notes URL) for the home page.
// The game is never rebuilt here; the site always serves the exact build the release tested.
//
// Usage: node scripts/fetch-game.mjs [--if-missing]
//   --if-missing  do nothing when a game and its release data are already there (used by `npm run dev`).
// Environment:
//   BAGGER_RELEASE_REPOSITORY  owner/repo to take the release from (default rgueldenpfennig/bagger)
//   GITHUB_TOKEN or GH_TOKEN   optional; raises the GitHub API rate limit (CI passes the workflow token)

import { Buffer } from 'node:buffer';
import { existsSync } from 'node:fs';
import { mkdir, rm, writeFile } from 'node:fs/promises';
import { dirname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, inflateRawSync } from 'node:zlib';

const siteRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const playDir = join(siteRoot, 'public', 'play');
const releaseFile = join(siteRoot, 'src', 'data', 'release.json');
const repository = process.env.BAGGER_RELEASE_REPOSITORY || 'rgueldenpfennig/bagger';
const token = process.env.GITHUB_TOKEN || process.env.GH_TOKEN;

if (process.argv.includes('--if-missing') && existsSync(releaseFile) && existsSync(join(playDir, 'index.html'))) {
  console.log('Game and release data are present; not fetching. Run `npm run fetch-game` to update them.');
  process.exit(0);
}

const release = await getJson(`https://api.github.com/repos/${repository}/releases/latest`);
const assetName = `bagger-web-${release.tag_name}.zip`;
const asset = release.assets.find((a) => a.name === assetName);
if (!asset) {
  fail(`Release ${release.tag_name} of ${repository} has no asset ${assetName}.`);
}

console.log(`Fetching ${assetName} (${release.tag_name}, published ${release.published_at})…`);
const zip = Buffer.from(await (await request(asset.browser_download_url, 'application/octet-stream')).arrayBuffer());

await rm(playDir, { recursive: true, force: true });
const count = await unzip(zip, playDir);
if (!existsSync(join(playDir, 'index.html'))) {
  fail(`${assetName} has no index.html at its root.`);
}

const data = {
  version: release.tag_name.replace(/^v/, ''),
  tag: release.tag_name,
  publishedAt: release.published_at,
  url: release.html_url,
};
await mkdir(dirname(releaseFile), { recursive: true });
await writeFile(releaseFile, `${JSON.stringify(data, null, 2)}\n`);
console.log(`Unpacked ${count} files into public/play/ and wrote src/data/release.json for version ${data.version}.`);

async function request(url, accept) {
  const headers = { Accept: accept, 'User-Agent': 'bagger-site-build', 'X-GitHub-Api-Version': '2022-11-28' };
  // Only the API gets the token: downloads redirect to other hosts that must not see it.
  if (token && url.startsWith('https://api.github.com/')) {
    headers.Authorization = `Bearer ${token}`;
  }
  const response = await fetch(url, { headers, redirect: 'follow' });
  if (!response.ok) {
    fail(`GET ${url} failed: HTTP ${response.status} ${response.statusText}`);
  }
  return response;
}

async function getJson(url) {
  return (await request(url, 'application/vnd.github+json')).json();
}

/** Extracts a (non-ZIP64) zip archive, checking every entry's CRC and refusing paths outside `target`. */
async function unzip(buffer, target) {
  const eocd = buffer.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
  if (eocd < 0) {
    fail('The release asset is not a zip archive.');
  }
  const entries = buffer.readUInt16LE(eocd + 10);
  let offset = buffer.readUInt32LE(eocd + 16);
  let written = 0;
  for (let i = 0; i < entries; i++) {
    if (buffer.readUInt32LE(offset) !== 0x02014b50) {
      fail('Corrupt zip central directory.');
    }
    const method = buffer.readUInt16LE(offset + 10);
    const crc = buffer.readUInt32LE(offset + 16);
    const compressedSize = buffer.readUInt32LE(offset + 20);
    const nameLength = buffer.readUInt16LE(offset + 28);
    const extraLength = buffer.readUInt16LE(offset + 30);
    const commentLength = buffer.readUInt16LE(offset + 32);
    const localOffset = buffer.readUInt32LE(offset + 42);
    const name = buffer.toString('utf8', offset + 46, offset + 46 + nameLength);
    offset += 46 + nameLength + extraLength + commentLength;

    if (name.endsWith('/')) {
      continue; // directories are created with their files
    }
    const path = resolve(target, name);
    if (!path.startsWith(target + sep)) {
      fail(`Refusing zip entry outside the target folder: ${name}`);
    }

    const dataStart = localOffset + 30 + buffer.readUInt16LE(localOffset + 26) + buffer.readUInt16LE(localOffset + 28);
    const raw = buffer.subarray(dataStart, dataStart + compressedSize);
    let content;
    if (method === 0) {
      content = raw;
    } else if (method === 8) {
      content = inflateRawSync(raw);
    } else {
      fail(`Unsupported zip compression method ${method} for ${name}.`);
    }
    if (crc32(content) !== crc) {
      fail(`CRC mismatch for ${name}.`);
    }

    await mkdir(dirname(path), { recursive: true });
    await writeFile(path, content);
    written++;
  }
  return written;
}

function fail(message) {
  console.error(`fetch-game: ${message}`);
  process.exit(1);
}
