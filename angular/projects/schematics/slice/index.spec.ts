import { fileURLToPath } from 'node:url';
import { Tree } from '@angular-devkit/schematics';
import { SchematicTestRunner, UnitTestTree } from '@angular-devkit/schematics/testing';
import { describe, expect, it } from 'vitest';

// Runs the built collection, as a consumer loads it.
const runner = new SchematicTestRunner(
    '@meadowlark-software/schematics',
    String(fileURLToPath(new URL('../../../dist/schematics/collection.json', import.meta.url))),
);

// Returns a client made by ng-new, rooted at the client's folder, where ng generate runs.
async function client(): Promise<UnitTestTree> {
    const made = await runner.runSchematic('ng-new', { name: 'angular-app', product: 'Wren', slice: 'Orders', item: 'Order', skipInstall: true });
    const inside = new UnitTestTree(Tree.empty());
    for (const file of made.files.filter((path) => path.startsWith('/angular-app/'))) {
        inside.create(file.slice('/angular-app'.length), made.readContent(file));
    }
    return inside;
}

async function added(slice = 'LineItems', item = 'LineItem'): Promise<UnitTestTree> {
    return runner.runSchematic('slice', { slice, item }, await client());
}

describe('slice', () => {
    it('adds the page, its API client and its tests, named as dotnet new and Angular each name a slice', async () => {
        const tree = await added();

        const page = tree.readContent('/src/app/line-items/line-items-page.ts');
        expect(page).toContain('export class LineItemsPage');
        expect(page).toContain("selector: 'app-line-items-page'");
        expect(tree.readContent('/src/app/line-items/line-items-client.service.ts')).toContain("'/api/lineitems'");
        expect(tree.readContent('/src/app/line-items/line-items-client.service.ts')).toContain("from '../api/wren-api'");
        expect(tree.files).toContain('/src/app/line-items/line-items-page.spec.ts');
        expect(tree.files.filter((file) => file.includes('__') || file.endsWith('.template'))).toEqual([]);
    });

    it('adds its words to the messages and keeps the others', async () => {
        const messages = JSON.parse((await added()).readContent('/messages/en.json')) as Record<string, string>;

        expect(messages['line_items_title']).toBe('LineItems');
        expect(messages['line_items_write']).toBe('Write');
        expect(messages['orders_title']).toBe('Orders');
        expect(messages['app_name']).toBe('Wren');
    });

    it('adds its page after the others, so the shell routes to it and links to it', async () => {
        const slices = (await added()).readContent('/src/app/slices.ts');

        expect(slices).toContain(
            [
                "        load: async () => (await import('./orders/orders-page')).OrdersPage,",
                '    },',
                '    {',
                "        path: 'line-items',",
                '        title: () => m.line_items_title(),',
                "        load: async () => (await import('./line-items/line-items-page')).LineItemsPage,",
                '    },',
                '];',
            ].join('\n'),
        );
    });

    it('writes LF line endings on every system', async () => {
        // On Windows, the slice's files had CRLF line endings, which the client's own format check rejects.
        const tree = await added();

        expect(tree.files.filter((file) => tree.readContent(file).includes('\r'))).toEqual([]);
    });

    it('refuses a slice the client already has', async () => {
        await expect(added('Orders', 'Order')).rejects.toThrow("The client already has the Orders slice's page, in src/app/orders/.");
    });

    it('refuses a client whose slices file has no list of pages', async () => {
        const tree = await client();
        tree.overwrite('/src/app/slices.ts', 'export const pages = [];\n');

        await expect(runner.runSchematic('slice', { slice: 'Invoices', item: 'Invoice' }, tree)).rejects.toThrow('src/app/slices.ts has no');
    });

    it('refuses a client not named as ng-new names it', async () => {
        const tree = await client();
        tree.overwrite('/package.json', '{ "name": "wren" }\n');

        await expect(runner.runSchematic('slice', { slice: 'Invoices', item: 'Invoice' }, tree)).rejects.toThrow(
            'The name in package.json is "wren". Set it to "<product>-app", as ng-new does.',
        );
    });
});
