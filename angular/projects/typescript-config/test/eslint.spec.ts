import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { ESLint } from 'eslint';
import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import angularConfig from '../../angular-config/eslint.js';
import typescriptConfig from '../eslint.js';

type Options = Omit<Parameters<typeof typescriptConfig>[0], 'tsconfigRootDir'>;

// A project of its own in a temporary folder, linted as a consumer lints it.
let project = '';

beforeAll(() => {
    project = mkdtempSync(join(tmpdir(), 'typescript-config-'));
    write(
        'tsconfig.json',
        JSON.stringify({ compilerOptions: { strict: true, module: 'esnext', moduleResolution: 'bundler', types: [] }, include: ['**/*.ts'] }),
    );
    write('values.ts', 'export const answer = 42;\nexport interface Answer {\n    readonly value: number;\n}\n');
});

afterAll(() => {
    rmSync(project, { recursive: true, force: true });
});

function write(file: string, text: string): void {
    mkdirSync(dirname(join(project, file)), { recursive: true });
    writeFileSync(join(project, file), text);
}

async function messagesOf(file: string, text: string, options: Options = {}): Promise<string[]> {
    write(file, text);
    const eslint = new ESLint({ cwd: project, overrideConfigFile: true, overrideConfig: typescriptConfig({ tsconfigRootDir: project, ...options }) });
    const [result] = await eslint.lintFiles([file]);
    return (result?.messages ?? []).map((message) => `${message.ruleId ?? 'fatal'}: ${message.message}`);
}

describe('the lint settings', { timeout: 60_000 }, () => {
    it('reject an inline type specifier in an import or an export', async () => {
        const messages = await messagesOf('inline.ts', "import { answer, type Answer } from './values';\nexport { answer, type Answer };\n");

        expect(messages).toEqual([
            'no-restricted-syntax: Import types in a statement of their own: import type { X }',
            'no-restricted-syntax: Export types in a statement of their own: export type { X }',
        ]);
    });

    it('accept a type import and export of their own', async () => {
        const messages = await messagesOf(
            'separate.ts',
            "import { answer } from './values';\nimport type { Answer } from './values';\nexport { answer };\nexport type { Answer };\n",
        );

        expect(messages).toEqual([]);
    });

    it('add restrictedSyntax to the bans on reading the time', async () => {
        const messages = await messagesOf('banned.ts', 'export const now = new Date();\nexport const empty = [].length;\n', {
            restrictedSyntax: [{ selector: "MemberExpression[property.name='length']", message: 'No length here' }],
            timeMessage: 'Use the clock',
        });

        expect(messages).toEqual(['no-restricted-syntax: Use the clock', 'no-restricted-syntax: No length here']);
    });

    it("lint javascriptFiles with Node's globals, as ES modules or CommonJS", async () => {
        const options = { javascriptFiles: ['scripts/**/*.{js,mjs,cjs}'] };

        expect(await messagesOf('scripts/run.mjs', 'console.log(process.argv.length, new URL(import.meta.url).pathname);\n', options)).toEqual([]);
        expect(await messagesOf('scripts/config.cjs', "module.exports = require('node:path').join(__dirname, 'x');\n", options)).toEqual([]);
        expect(await messagesOf('scripts/config.js', "module.exports = require('node:path').join(__dirname, 'x');\n", options)).toEqual([]);
        expect(await messagesOf('scripts/broken.mjs', 'console.log(undeclared);\n', options)).toEqual(["no-undef: 'undeclared' is not defined."]);
    });

    it('apply no rules to JavaScript unless javascriptFiles names it', async () => {
        expect(await messagesOf('scripts/other.mjs', 'console.log(undeclared);\n')).toEqual([]);
    });
});

describe("the Angular client's lint settings", { timeout: 60_000 }, () => {
    async function angularMessagesOf(file: string, text: string, options: Omit<Parameters<typeof angularConfig>[0], 'tsconfigRootDir'>): Promise<string[]> {
        write(file, text);
        const eslint = new ESLint({ cwd: project, overrideConfigFile: true, overrideConfig: angularConfig({ tsconfigRootDir: project, ...options }) });
        const [result] = await eslint.lintFiles([file]);
        return (result?.messages ?? []).map((message) => `${message.ruleId ?? 'fatal'}: ${message.message}`);
    }

    it("lint javascriptFiles as the TypeScript settings do, and apply extensions after Angular's", async () => {
        const options = {
            javascriptFiles: ['scripts/**/*.mjs'],
            extensions: [{ files: ['legacy/**/*.ts'], rules: { '@typescript-eslint/no-explicit-any': 'off' as const } }],
        };

        expect(await angularMessagesOf('scripts/angular-broken.mjs', 'console.log(undeclared);\n', options)).toEqual([
            "no-undef: 'undeclared' is not defined.",
        ]);
        expect(await angularMessagesOf('legacy/loose.ts', 'export const loose: any = 1;\n', options)).toEqual([]);
        expect(await angularMessagesOf('strict/loose.ts', 'export const loose: any = 1;\n', options)).toEqual([
            '@typescript-eslint/no-explicit-any: Unexpected any. Specify a different type.',
        ]);
    });
});
