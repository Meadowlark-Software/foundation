import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SchematicTestRunner } from '@angular-devkit/schematics/testing';
import type { UnitTestTree } from '@angular-devkit/schematics/testing';
import { describe, expect, it } from 'vitest';
import nvmrc from '../../../.nvmrc?raw';
import workspace from '../../../package.json' with { type: 'json' };
import library from '../../angular/package.json' with { type: 'json' };
import config from '../../angular-config/package.json' with { type: 'json' };
import schematics from '../package.json' with { type: 'json' };

// Runs the built collection, as a consumer loads it.
const runner = new SchematicTestRunner(
    '@meadowlark-software/schematics',
    String(fileURLToPath(new URL('../../../dist/schematics/collection.json', import.meta.url))),
);

interface Manifest {
    readonly scripts: Readonly<Record<string, string>>;
    readonly dependencies: Readonly<Record<string, string>>;
    readonly devDependencies: Readonly<Record<string, string>>;
}

async function client(options: Readonly<Record<string, unknown>> = {}): Promise<UnitTestTree> {
    return runner.runSchematic('ng-new', {
        name: 'angular-app',
        product: 'Wren',
        slice: 'Orders',
        item: 'Order',
        skipInstall: true,
        ...options,
    });
}

function manifestOf(tree: UnitTestTree): Manifest {
    return JSON.parse(tree.readContent('/angular-app/package.json')) as Manifest;
}

describe('ng-new', () => {
    it('makes the client in its folder, with its files named for the first slice', async () => {
        const tree = await client();

        expect(tree.files).toContain('/angular-app/src/app/orders/orders-page.ts');
        expect(tree.files).toContain('/angular-app/src/app/orders/orders-client.service.ts');
        expect(tree.files).toContain('/angular-app/.gitignore');
        expect(tree.files).toContain('/angular-app/.nvmrc');
        expect(tree.files.filter((file) => !file.startsWith('/angular-app/'))).toEqual([]);
        expect(tree.files.filter((file) => file.includes('__') || file.endsWith('.template'))).toEqual([]);
        expect(tree.files.filter((file) => tree.readContent(file).includes('<%'))).toEqual([]);
    });

    it("keeps this machine's packages and builds out of the image the app host builds it in", async () => {
        // The image copies the client over the packages it installed. Packages from this machine, built for another
        // system, would replace them and fail the build.
        const ignored = (await client()).readContent('/angular-app/.dockerignore').split('\n');

        expect(ignored).toContain('node_modules/');
        expect(ignored).toContain('dist/');
        expect(ignored).toContain('.angular/');
    });

    it('calls the API that dotnet new meadowlark names for the product', async () => {
        const tree = await client();

        expect(manifestOf(tree).scripts['api:types']).toContain('../openapi/wren-api.json -o src/app/api/wren-api.ts');
        expect(tree.readContent('/angular-app/src/app/orders/orders-client.service.ts')).toContain("from '../api/wren-api'");
        expect(tree.readContent('/angular-app/proxy.conf.js')).toContain("process.env['services__wren-api__http__0']");
    });

    it("signs in through the API's provider, whose answer the development server sends on to the API", async () => {
        const tree = await client();

        const page = tree.readContent('/angular-app/src/app/sign-in/sign-in-page.ts');
        expect(page).toContain('this.session.signInThroughProvider(');
        expect(page).toContain('this.session.signInByName(');
        expect(tree.files).toContain('/angular-app/src/app/sign-in/sign-in-page.spec.ts');
        expect(tree.readContent('/angular-app/proxy.conf.js')).toContain("'/signin-oidc': api");
    });

    it('names a slice of more than one word as dotnet new and Angular each do', async () => {
        const tree = await client({ slice: 'LineItems', item: 'LineItem' });

        const page = tree.readContent('/angular-app/src/app/line-items/line-items-page.ts');
        expect(page).toContain('export class LineItemsPage');
        expect(page).toContain("selector: 'app-line-items-page'");
        expect(page).toContain('m.line_items_title()');
        expect(tree.readContent('/angular-app/src/app/line-items/line-items-client.service.ts')).toContain("'/api/lineitems'");
        expect(tree.readContent('/angular-app/messages/en.json')).toContain('"line_items_title": "LineItems"');
    });

    it('writes LF line endings on every system', async () => {
        // On Windows, every file had CRLF line endings, which the client's own format check rejects.
        const tree = await client();

        expect(tree.files.filter((file) => tree.readContent(file).includes('\r'))).toEqual([]);
    });

    it('adds the first slice the way the slice schematic adds the next', async () => {
        const tree = await client();

        expect(tree.readContent('/angular-app/src/app/slices.ts')).toContain("load: async () => (await import('./orders/orders-page')).OrdersPage,");
        expect(tree.readContent('/angular-app/src/app/app.routes.ts')).toContain("redirectTo: 'orders'");
        expect(JSON.parse(tree.readContent('/angular-app/angular.json')).cli.schematicCollections).toContain('@meadowlark-software/schematics');
    });

    it('pins the versions this workspace builds and tests with', async () => {
        const manifest = manifestOf(await client());
        const pinned = { ...manifest.dependencies, ...manifest.devDependencies };
        const ours: Readonly<Record<string, string>> = workspace.devDependencies;

        for (const [name, version] of Object.entries(pinned)) {
            expect({ name, version }).toEqual({ name, version: expect.stringMatching(/^\d+\.\d+\.\d+$/) });
        }
        expect(pinned['@meadowlark-software/angular']).toBe(library.version);
        expect(pinned['@meadowlark-software/angular-config']).toBe(config.version);
        expect(pinned['@meadowlark-software/schematics']).toBe(schematics.version);
        const shared = Object.keys(pinned).filter((name) => name in ours);
        expect(shared).toContain('@angular/core');
        for (const name of shared) {
            expect({ name, version: pinned[name] }).toEqual({ name, version: ours[name] });
        }
        expect((await client()).readContent('/angular-app/.nvmrc')).toBe(nvmrc);
    });

    it("checks the client's messages, which pass, and recompiles them as they change while it serves", async () => {
        const tree = await client();
        const folder = mkdtempSync(join(tmpdir(), 'ng-new-'));
        try {
            for (const file of tree.files.filter((path) => path.startsWith('/angular-app/'))) {
                const path = join(folder, file.slice('/angular-app/'.length));
                mkdirSync(dirname(path), { recursive: true });
                writeFileSync(path, tree.readContent(file));
            }
            const bin = fileURLToPath(new URL('../../angular-config/messages.mjs', import.meta.url));
            const checked = spawnSync(process.execPath, [bin, 'check'], { cwd: folder, encoding: 'utf8' });

            expect({ status: checked.status, errors: checked.stderr }).toEqual({ status: 0, errors: '' });
        } finally {
            rmSync(folder, { recursive: true, force: true });
        }
        const scripts = manifestOf(tree).scripts;
        expect(scripts['messages:check']).toBe('meadowlark-messages check');
        expect(scripts['check']).toContain('npm run messages:check');
        expect(tree.readContent('/angular-app/scripts/serve.mjs')).toContain(
            "'compile', '--project', './project.inlang', '--outdir', './src/paraglide', '--watch'",
        );
    });

    it('installs the packages unless told not to', async () => {
        await client({ skipInstall: false });
        expect(runner.tasks.map((task) => task.name)).toEqual(['node-package']);
    });
});
