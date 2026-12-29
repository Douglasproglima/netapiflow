import { spawnSync } from 'node:child_process';
import { cp, mkdir, readFile, writeFile } from 'node:fs/promises';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const NUGET_ORG = 'https://api.nuget.org/v3/index.json';
const ADVISORY_WARNINGS = 'NU1901%3BNU1902%3BNU1903%3BNU1904';

export const repoRoot = join(dirname(fileURLToPath(import.meta.url)), '..');

export async function previousPublishedVersion() {
  return (await readFile(join(repoRoot, 'tests/real-package/previous-published-version.txt'), 'utf8')).trim();
}

export async function buildAppAgainstPackages({ template, directory, version, sources, packages }) {
  await mkdir(directory, { recursive: true });
  await cp(join(repoRoot, template), directory, { recursive: true });
  await writeFile(join(directory, 'nuget.config'), nugetConfig(sources));

  for (const id of packages) {
    run('dotnet', ['add', 'package', id, '--version', `[${version}]`, '--no-restore'], directory);
  }

  run('dotnet', ['build', '-c', 'Release', '-p:TreatWarningsAsErrors=true', `-p:WarningsNotAsErrors=${ADVISORY_WARNINGS}`], directory);
}

function run(command, args, directory) {
  const result = spawnSync(command, args, { cwd: directory, stdio: 'inherit' });
  if (result.error) {
    throw result.error;
  }

  if (result.status !== 0) {
    throw new Error(`"${command} ${args.join(' ')}" exited with ${result.status} in ${directory}.`);
  }
}

function nugetConfig(sources) {
  const lines = sources.map((source, index) => `    <add key="source-${index + 1}" value="${source}" />`);
  return `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
${lines.join('\n')}
  </packageSources>
</configuration>
`;
}

export function parseBuildArguments(argumentList) {
  const options = {};
  for (let index = 0; index < argumentList.length; index += 2) {
    const name = argumentList[index];
    const value = argumentList[index + 1];
    if (name === '--out' || name === '--feed') {
      options[name.slice(2)] = resolve(value);
    } else if (name === '--version') {
      options.version = value;
    } else {
      throw new Error(`Unknown argument "${name}". Use --out <folder> --feed <folder> --version <version>.`);
    }
  }

  for (const required of ['out', 'feed', 'version']) {
    if (!options[required]) {
      throw new Error(`Pass --${required}.`);
    }
  }

  return options;
}
