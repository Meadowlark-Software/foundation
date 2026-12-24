// Builds @meadowlark-software/schematics into dist/schematics. It compiles the factories to CommonJS, which the
// schematics engine loads, and copies the collection, the schemas, the client's files, and the repository's license and
// changelog.
import { execFileSync } from 'node:child_process';
import { cpSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const source = new URL('./', import.meta.url);
const output = new URL('../../dist/schematics/', import.meta.url);

rmSync(output, { recursive: true, force: true });
const tsc = fileURLToPath(new URL('../../node_modules/typescript/bin/tsc', import.meta.url));
execFileSync(process.execPath, [tsc, '-p', fileURLToPath(new URL('tsconfig.build.json', source))], { stdio: 'inherit' });
for (const path of ['package.json', 'README.md', 'collection.json', 'ng-new/schema.json', 'ng-new/files', 'slice/schema.json', 'slice/files']) {
    cpSync(new URL(path, source), new URL(path, output), { recursive: true });
}
for (const file of ['LICENSE', 'CHANGELOG.md']) {
    cpSync(new URL(`../../../${file}`, source), new URL(file, output));
}

// The client's package.json has "$workspace" for every version. Replace it with the version this workspace builds and
// tests with or, for the packages built here, the version being released.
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
            throw new Error(`The version of ${name} in the client's package.json is '${version}'. Set it to '$workspace'.`);
        }
        if (!(name in versions)) {
            throw new Error(`The client's dependency ${name} is not in the workspace's devDependencies. Add it there.`);
        }
        client[section][name] = versions[name];
    }
}
writeFileSync(clientManifest, `${JSON.stringify(client, null, 2)}\n`);
