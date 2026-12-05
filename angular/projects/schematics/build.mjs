// Builds @meadowlark-software/schematics into dist/schematics: the factory, compiled to CommonJS as the schematics engine
// loads it, beside the collection, the schema and the client's files, which are copied as they are, and the license.
import { execFileSync } from 'node:child_process';
import { cpSync, rmSync } from 'node:fs';

const source = new URL('./', import.meta.url);
const output = new URL('../../dist/schematics/', import.meta.url);

rmSync(output, { recursive: true, force: true });
execFileSync('npx', ['tsc', '-p', new URL('tsconfig.build.json', source).pathname], { stdio: 'inherit' });
for (const path of ['package.json', 'README.md', 'collection.json', 'ng-new/schema.json', 'ng-new/files']) {
    cpSync(new URL(path, source), new URL(path, output), { recursive: true });
}
cpSync(new URL('../../../LICENSE', source), new URL('LICENSE', output));
