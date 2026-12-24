import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

const bin = fileURLToPath(new URL('../messages.mjs', import.meta.url));

interface Run {
    readonly status: number | null;
    readonly output: string;
}

// The path of a temporary client, where each test runs the command as a client's scripts do.
let client = '';

beforeEach(() => {
    client = mkdtempSync(join(tmpdir(), 'messages-'));
});

afterEach(() => {
    rmSync(client, { recursive: true, force: true });
});

function write(file: string, text: string): void {
    mkdirSync(dirname(join(client, file)), { recursive: true });
    writeFileSync(join(client, file), text);
}

function read(file: string): string {
    return String(readFileSync(join(client, file), 'utf8'));
}

function run(args: readonly string[], input?: string): Run {
    const result = spawnSync(process.execPath, [bin, ...args], { cwd: client, encoding: 'utf8', input });
    return { status: result.status, output: `${result.stdout}${result.stderr}` };
}

function component(file: string, template: string, field = 'protected readonly m = m;'): void {
    write(
        file,
        `import { Component } from '@angular/core';\nimport { m } from '../paraglide/messages.js';\n\n@Component({\n    selector: 'app-page',\n    template: \`${template}\`,\n})\nexport class Page {\n    ${field}\n}\n`,
    );
}

/** Writes an inlang project with the given locales, and its message files: one per locale, or one per name and locale. */
function project(locales: readonly string[], files: Readonly<Record<string, Readonly<Record<string, Readonly<Record<string, string>>>>>>): void {
    const names = Object.keys(files);
    const pathPattern = names.length === 1 && names[0] === '' ? './messages/{locale}.json' : names.map((name) => `./messages/{locale}/${name}.json`);
    write('project.inlang/settings.json', JSON.stringify({ baseLocale: locales[0], locales, 'plugin.inlang.messageFormat': { pathPattern } }));
    for (const [name, byLocale] of Object.entries(files)) {
        for (const [locale, messages] of Object.entries(byLocale)) {
            write(name === '' ? `messages/${locale}.json` : `messages/${locale}/${name}.json`, JSON.stringify(messages));
        }
    }
}

describe('meadowlark-messages text', { timeout: 30_000 }, () => {
    it('passes templates that show their text through messages', () => {
        component('src/app/page.ts', '<h1>{{ m.page_title() }}</h1><input [placeholder]="m.page_hint()" autocomplete="username" /> <p>{{ count }} / 3</p>');

        expect(run(['text'])).toEqual({ status: 0, output: 'Every template shows its text through messages.\n' });
    });

    it('reports text between tags, around an interpolation, in a case and in an attribute a person reads, with its line', () => {
        component(
            'src/app/page.ts',
            '\n        <h1>Orders</h1>\n        <p>Written {{ ago }}</p>\n        @switch (state) {\n            @case (1) {\n                <p>Loading</p>\n            }\n        }\n        <img alt="A chart" type="image" />\n    ',
        );

        const { status, output } = run(['text']);

        expect(status).toBe(1);
        expect(output.split('\n')).toEqual([
            'src/app/page.ts:7: "Orders" is not a message',
            'src/app/page.ts:8: "Written" is not a message',
            'src/app/page.ts:11: "Loading" is not a message',
            'src/app/page.ts:14: "A chart" is not a message',
            'Found 4 problem(s) in the templates.',
            '',
        ]);
    });

    it("reads a template in its own file, and leaves out the components' specs", () => {
        write('src/app/page.ts', "@Component({ selector: 'app-page', templateUrl: './page.html' })\nexport class Page {}\n");
        write('src/app/page.html', '<p>{{ m.page_title() }}</p>\n<p title="Hello">x</p>\n');
        component('src/app/page.spec.ts', '<p>Ignored</p>');

        expect(run(['text'])).toEqual({
            status: 1,
            output: 'src/app/page.html:2: "Hello" is not a message\nFound 1 problem(s) in the templates.\n',
        });
    });

    it('allows the text each --allow pattern matches, but not other words beside it', () => {
        component('src/app/page.ts', '<h1>Wren</h1><p>12 ISK</p><p>Welcome to Wren</p>');

        expect(run(['text', '--allow', '^Wren$', '--allow', 'ISK']).output).toBe(
            'src/app/page.ts:6: "Welcome to Wren" is not a message\nFound 1 problem(s) in the templates.\n',
        );
        expect(run(['text', '--allow', 'Wren', '--allow', 'ISK', '--allow', 'Welcome to']).status).toBe(0);
    });

    it('reads a template in quotes, and every component in a file', () => {
        write(
            'src/app/page.ts',
            "@Component({ selector: 'app-a', template: '<p>Single</p>' })\nexport class A {}\n\n@Component({\n    selector: 'app-b',\n    template: \"<p title='Double'>{{ m.b() }}</p>\",\n})\nexport class B {}\n",
        );

        expect(run(['text']).output.split('\n')).toEqual([
            'src/app/page.ts:1: "Single" is not a message',
            'src/app/page.ts:6: "Double" is not a message',
            'Found 2 problem(s) in the templates.',
            '',
        ]);
    });

    it('fails, naming the file, on a component whose template it cannot find', () => {
        write('src/app/page.ts', "@Component({ selector: 'app-page', templateUrl: './missing.html' })\nexport class Page {}\n");
        write('src/app/other.ts', "@Component({ selector: 'app-other', template: someTemplate })\nexport class Other {}\n");

        expect(run(['text'])).toEqual({ status: 1, output: 'src/app/other.ts:1: the component must set template or templateUrl to a string literal.\n' });
        rmSync(join(client, 'src/app/other.ts'));
        expect(run(['text'])).toEqual({ status: 1, output: 'src/app/page.ts:1: the template src/app/missing.html does not exist.\n' });
    });

    it('fails on a template that does not parse', () => {
        component('src/app/page.ts', '<p>{{ m.page_title() }}</p>\n@if (open) {\n<p>{{ m.page_open() }}</p>');

        const { status, output } = run(['text']);

        expect(status).toBe(1);
        expect(output).toMatch(/^src\/app\/page\.ts:\d+: the template does not parse: /);
    });

    it('checks the components --components names', () => {
        component('src/app/page.component.ts', '<p>{{ m.page_title() }}</p>');
        component('src/app/other.ts', '<p>Not a component of this layout</p>');

        expect(run(['text', '--components', 'src/app/**/*.component.ts']).status).toBe(0);
        expect(run(['text']).status).toBe(1);
    });
});

describe('meadowlark-messages templates', { timeout: 30_000 }, () => {
    it("rewrites a component's messages to those its template uses, in order", () => {
        component(
            'src/app/page.ts',
            '<h1>{{ m.page_title() }}</h1><p>{{ m.page_none() }} {{ m.page_title() }}</p>',
            'protected readonly m = { page_old: m.page_old };',
        );

        expect(run(['templates'])).toEqual({ status: 0, output: '1 component(s) updated.\n' });
        expect(read('src/app/page.ts')).toContain('    protected readonly m = { page_none: m.page_none, page_title: m.page_title };\n');
    });

    it('leaves alone a component whose messages are right however they are laid out, or that gives its template every message', () => {
        const field = 'protected readonly m = {\n        page_title: m.page_title,\n        page_none: m.page_none,\n    };';
        component('src/app/page.ts', '<h1>{{ m.page_title() }}</h1><p>{{ m.page_none() }}</p>', field);
        component('src/app/all.ts', '<h1>{{ m.page_title() }}</h1>');
        const before = read('src/app/page.ts');

        expect(run(['templates'])).toEqual({ status: 0, output: '0 component(s) updated.\n' });
        expect(read('src/app/page.ts')).toBe(before);
    });

    it('with --check, writes nothing and names each component out of date', () => {
        component('src/app/page.ts', '<h1>{{ m.page_title() }}</h1>', 'protected readonly m = {};');
        const before = read('src/app/page.ts');

        expect(run(['templates', '--check'])).toEqual({
            status: 1,
            output: 'The m objects of these components do not match their templates. To update them, run meadowlark-messages templates:\n  src/app/page.ts\n',
        });
        expect(read('src/app/page.ts')).toBe(before);
    });
});

describe('meadowlark-messages keys', { timeout: 30_000 }, () => {
    it('fails a key in a file other than the one its name starts with', () => {
        project(['en'], {
            orders: { en: { $schema: 'x', orders_title: 'Orders', order_lines_title: 'Lines' } },
            order_lines: { en: { order_lines_none: 'None' } },
        });

        expect(run(['keys'])).toEqual({
            status: 1,
            output: "messages/en/orders.json: order_lines_title does not belong in this file.\nEach key must start with its file's name and an underscore. If several file names match, use the longest.\n",
        });
    });

    it('takes any key in a project with one file per language', () => {
        project(['en', 'de'], { '': { en: { title: 'Orders' }, de: { title: 'Aufträge' } } });

        expect(run(['keys']).status).toBe(0);
    });
});

describe('meadowlark-messages set and remove', { timeout: 30_000 }, () => {
    it('adds and changes messages in every language, each in the file its key starts with', () => {
        project(['en', 'de'], {
            app: { en: { app_name: 'Wren' }, de: { app_name: 'Wren' } },
            orders: { en: { orders_title: 'Orders' }, de: { orders_title: 'Order' } },
        });

        const given = { orders_title: { en: 'Orders', de: 'Aufträge' }, orders_none: { en: 'None yet', de: 'Noch keine' } };
        expect(run(['set', '-'], JSON.stringify(given))).toEqual({ status: 0, output: '2 message(s) set in 2 language(s).\n' });

        expect(JSON.parse(read('messages/de/orders.json'))).toEqual({ orders_title: 'Aufträge', orders_none: 'Noch keine' });
        expect(read('messages/en/orders.json')).toBe('{\n  "orders_title": "Orders",\n  "orders_none": "None yet"\n}\n');
        expect(JSON.parse(read('messages/en/app.json'))).toEqual({ app_name: 'Wren' });
    });

    it('writes nothing when a message lacks a language, names one the project lacks, or starts with no file name', () => {
        project(['en', 'de'], { orders: { en: {}, de: {} }, app: { en: {}, de: {} } });
        write('given.json', JSON.stringify({ orders_title: { en: 'Orders' }, orders_none: { en: 'None', de: 'Keine', fr: 'Aucun' } }));

        expect(run(['set', 'given.json'])).toEqual({
            status: 1,
            output: 'No messages were set, because these have missing or unknown languages:\n  orders_title: missing de\n  orders_none: unknown fr\n',
        });
        expect(run(['set', '-'], JSON.stringify({ title: { en: 'Orders', de: 'Aufträge' } }))).toEqual({
            status: 1,
            output: "title does not start with a message file's name (orders, app).\n",
        });
        expect(read('messages/en/orders.json')).toBe('{}');
    });

    it('removes nothing when one of the keys is missing from a language', () => {
        project(['en', 'de'], { '': { en: { title: 'Orders', none: 'None' }, de: { title: 'Aufträge' } } });
        const before = [read('messages/en.json'), read('messages/de.json')];

        expect(run(['remove', 'title', 'none'])).toEqual({ status: 1, output: 'none is not in messages/de.json. No messages were removed.\n' });
        expect([read('messages/en.json'), read('messages/de.json')]).toEqual(before);
    });

    it('removes messages from every language, and refuses one a language lacks', () => {
        project(['en', 'de'], { '': { en: { title: 'Orders', none: 'None' }, de: { title: 'Aufträge' } } });

        expect(run(['remove', 'title'])).toEqual({ status: 0, output: '1 message(s) removed from 2 language(s).\n' });
        expect(JSON.parse(read('messages/de.json'))).toEqual({});
        expect(run(['remove', 'none'])).toEqual({ status: 1, output: 'none is not in messages/de.json. No messages were removed.\n' });
    });
});

describe('meadowlark-messages', { timeout: 30_000 }, () => {
    it('lists the messages no source file uses', () => {
        project(['en'], { '': { en: { $schema: 'x', page_title: 'Title', page_old: 'Old', page_hint: 'Hint' } } });
        component('src/app/page.ts', '<h1>{{ m.page_title() }}</h1>');
        write('src/app/page.html', '{{ m.page_hint() }}');

        expect(run(['unused'])).toEqual({ status: 0, output: 'page_old\n' });
    });

    it('runs text, templates --check and keys for check, from the project --project names', () => {
        mkdirSync(join(client, 'i18n'));
        write(
            'i18n/project.inlang/settings.json',
            JSON.stringify({ baseLocale: 'en', locales: ['en'], 'plugin.inlang.messageFormat': { pathPattern: './messages/{locale}.json' } }),
        );
        write('i18n/messages/en.json', '{ "page_title": "Title" }');
        component('src/app/page.ts', '<h1>{{ m.page_title() }}</h1>', 'protected readonly m = { page_title: m.page_title };');

        expect(run(['check', '--project', 'i18n/project.inlang'])).toEqual({
            status: 0,
            output: "Every template shows its text through messages.\nEvery component's m object matches its template.\nEvery key is in the file its name starts with.\n",
        });
        expect(run(['check']).output).toBe(
            "Every template shows its text through messages.\nEvery component's m object matches its template.\nproject.inlang/settings.json does not exist. Specify the inlang project with --project.\n",
        );
    });

    it('prints how to use it for an unknown command', () => {
        const { status, output } = run(['translate']);

        expect(status).toBe(2);
        expect(output).toMatch(/^usage: meadowlark-messages <command> \[options\]/);
    });
});
