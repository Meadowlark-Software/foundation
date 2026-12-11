// Builds @meadowlark-software/schematics into dist/schematics: the factory, compiled to CommonJS as the schematics engine
// loads it, beside the collection, the schema and the client's files, which are copied as they are, and the repository's
// license and changelog.
import { execFileSync } from 'node:child_process';
import { cpSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';

const source = new URL('./', import.meta.url);
const output = new URL('../../dist/schematics/', import.meta.url);

rmSync(output, { recursive: true, force: true });
execFileSync('npx', ['tsc', '-p', new URL('tsconfig.build.json', source).pathname], { stdio: 'inherit' });
for (const path of ['package.json', 'README.md', 'collection.json', 'ng-new/schema.json', 'ng-new/files', 'slice/schema.json', 'slice/files']) {
    cpSync(new URL(path, source), new URL(path, output), { recursive: true });
}
for (const file of ['LICENSE', 'CHANGELOG.md']) {
    cpSync(new URL(`../../../${file}`, source), new URL(file, output));
}

// The client's package.json names no versions, only "$workspace": it installs what this workspace builds and tests
// with, and the library and config at the versions being released, so updating the workspace updates the client.
const readJson = (url) => JSON.parse(readFileSync(url, 'utf8'));
const workspace = new URL('../../', import.meta.url);
const versions = { ...readJson(new URL('package.json', workspace)).devDependencies };
for (const project of readdirSync(new URL('projects/', workspace))) {
    const manifest = readJson(new URL(`projects/${project}/package.json`, workspace));
    versions[manifest.name] = manifest.version;
}
const clientManifest = new URL('ng-new/files/package.json.template', output);
const client = readJson(clientManifest);
for (const section of ['dependencies', 'devDependencies']) {
    for (const [name, version] of Object.entries(client[section])) {
        if (version !== '$workspace') {
            throw new Error(`The client's ${name} is ${version}; expected "$workspace", so the workspace sets it.`);
        }
        if (!(name in versions)) {
            throw new Error(`The client's ${name} is not in the workspace's devDependencies; add it there.`);
        }
        client[section][name] = versions[name];
    }
}
writeFileSync(clientManifest, `${JSON.stringify(client, null, 2)}\n`);
