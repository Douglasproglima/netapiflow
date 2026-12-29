import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { NUGET_ORG, buildAppAgainstPackages, parseBuildArguments, previousPublishedVersion } from './app-builder.mjs';

const TEMPLATE = 'tests/real-package/database-app';
const PACKAGES = ['NetApiFlow', 'NetApiFlow.Dashboard', 'NetApiFlow.EntityFrameworkCore', 'NetApiFlow.Storage.PostgreSql', 'NetApiFlow.Storage.SqlServer'];

async function main() {
  const options = parseBuildArguments(process.argv.slice(2));
  const previousVersion = await previousPublishedVersion();

  await buildAppAgainstPackages({ template: TEMPLATE, directory: join(options.out, 'new'), version: options.version, sources: [options.feed, NUGET_ORG], packages: PACKAGES });
  await buildAppAgainstPackages({ template: TEMPLATE, directory: join(options.out, 'old'), version: previousVersion, sources: [NUGET_ORG], packages: PACKAGES });

  console.log(`\nBuilt the database app against ${options.version} (new, from the feed) and ${previousVersion} (old, from nuget.org).`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  await main();
}
