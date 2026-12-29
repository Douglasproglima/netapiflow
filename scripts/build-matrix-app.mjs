import { pathToFileURL } from 'node:url';
import { NUGET_ORG, buildAppAgainstPackages, parseBuildArguments } from './app-builder.mjs';

const TEMPLATE = 'tests/real-package/matrix-app';
const PACKAGES = ['NetApiFlow', 'NetApiFlow.Dashboard', 'NetApiFlow.Storage.PostgreSql', 'NetApiFlow.Storage.SqlServer'];

async function main() {
  const options = parseBuildArguments(process.argv.slice(2));
  await buildAppAgainstPackages({ template: TEMPLATE, directory: options.out, version: options.version, sources: [options.feed, NUGET_ORG], packages: PACKAGES });
  console.log(`\nBuilt the matrix app against ${options.version}, for net8.0 and net10.0.`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
