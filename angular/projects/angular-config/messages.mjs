#!/usr/bin/env node
// Checks and changes a client's Paraglide messages, run from the client's folder. `meadowlark-messages help` lists the
// commands and options; the README says how a client uses them.
import { existsSync, globSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { parseArgs } from 'node:util';

const USAGE = `usage: meadowlark-messages <command> [options]

  check                     text, templates --check and keys, as a client's check runs them
  text                      fails when a template shows text that is not a message
  templates [--check]       rewrites each component's \`protected readonly m = { ... }\` to the messages its template
                            uses; with --check, writes nothing and fails when one is out of date
  keys                      fails when a key does not start with its file's name, if there are several files
  set <file.json | ->       adds or changes messages in every language: { "key": { "en": "...", ... }, ... }
  remove <key> ...          removes messages from every language
  unused                    lists messages no source file uses

  --project <folder>        the inlang project (default ./project.inlang)
  --components <glob>       the components, without their specs (default src/app/**/*.ts)
  --sources <glob>          the files unused searches (default src/app/**/*.{ts,html})
  --allow <pattern>         text any language shows as it is, such as the product's name, as a regular expression;
                            repeat it for each`;

/** Attributes a person reads or hears. */
const READ = new Set(['title', 'placeholder', 'alt', 'aria-label', 'aria-description', 'label']);

/** A word: two letters in a row in any script, so symbols, numbers and punctuation pass. */
const WORD = /\p{L}{2}/u;

/** A component's messages for its template, as `templates` writes them. */
const FIELD = /protected readonly m = \{[^}]*\};/s;

/** A template given inline, in backticks or quotes, or the address of its own file. */
const TEMPLATE = /\b(?:template:\s*(`(?:[^`\\]|\\.)*`|'(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*")|templateUrl:\s*(['"])(.*?)\2)/s;

/** Template nodes' properties that hold no template text of their own: source spans and expressions. */
const SKIPPED = new Set(['sourceSpan', 'startSourceSpan', 'endSourceSpan', 'keySpan', 'valueSpan', 'nameSpan', 'i18n', 'handler', 'value', 'expression']);

/** Raised for a problem the user fixes: printed without a stack, with exit code 1. */
class Failure extends Error {}

const { values: options, positionals } = parseArgs({
    allowPositionals: true,
    options: {
        project: { type: 'string', default: './project.inlang' },
        components: { type: 'string', default: 'src/app/**/*.ts' },
        sources: { type: 'string', default: 'src/app/**/*.{ts,html}' },
        allow: { type: 'string', multiple: true, default: [] },
        check: { type: 'boolean', default: false },
    },
});
const [command, ...rest] = positionals;

try {
    if (command === 'check' && rest.length === 0) {
        await text();
        templates(true);
        keys();
    } else if (command === 'text' && rest.length === 0) {
        await text();
    } else if (command === 'templates' && rest.length === 0) {
        templates(options.check);
    } else if (command === 'keys' && rest.length === 0) {
        keys();
    } else if (command === 'set' && rest.length === 1) {
        set(rest[0]);
    } else if (command === 'remove' && rest.length > 0) {
        remove(rest);
    } else if (command === 'unused' && rest.length === 0) {
        unused();
    } else {
        (command === 'help' ? console.log : console.error)(USAGE);
        process.exit(command === 'help' ? 0 : 2);
    }
} catch (error) {
    if (!(error instanceof Failure)) {
        throw error;
    }

    console.error(error.message);
    process.exit(1);
}

/** A string literal's text, with its escapes read. */
function unquote(literal) {
    const escapes = { n: '\n', r: '\r', t: '\t' };
    return literal.slice(1, -1).replace(/\\(.)/gs, (_escape, character) => escapes[character] ?? character);
}

/**
 * Each component, in the order of its file and of the decorators in it, with its template and the line in its file
 * that the template's first line is on.
 *
 * @throws Failure if a component has no template it can read.
 */
function components() {
    return globSync(options.components, { exclude: (path) => path.endsWith('.spec.ts') })
        .sort()
        .flatMap((path) => {
            const source = readFileSync(path, 'utf8');
            const starts = [...source.matchAll(/@Component\s*\(/g)].map((match) => match.index);
            return starts.map((start, index) => {
                const decorator = source.slice(start, starts[index + 1] ?? source.length);
                const found = TEMPLATE.exec(decorator);
                const line = (at) => source.slice(0, at).split('\n').length;
                if (found === null) {
                    throw new Failure(`${path}:${line(start)}: the component has no template or templateUrl this can read.`);
                }

                if (found[1] !== undefined) {
                    const at = start + found.index + found[0].indexOf(found[1]);
                    return { path, source, template: unquote(found[1]), where: path, offset: line(at) - 1 };
                }

                const file = join(dirname(path), found[3]);
                if (!existsSync(file)) {
                    throw new Failure(`${path}:${line(start + found.index)}: the template ${file} does not exist.`);
                }

                return { path, source, template: readFileSync(file, 'utf8'), where: file, offset: 0 };
            });
        });
}

/** Fails when a template shows text that is not a message: between tags, around an interpolation, or in an attribute a person reads. */
async function text() {
    // Angular's own compiler, so the check sees what Angular renders; loaded here so the other commands need no Angular
    const { parseTemplate } = await import('@angular/compiler');
    const allowed = options.allow.map((pattern) => new RegExp(pattern, 'gsu'));
    const problems = [];
    for (const { template, where, offset } of components()) {
        const report = (value, node) => {
            const left = allowed.reduce((remaining, pattern) => remaining.replace(pattern, ' '), value).trim();
            if (WORD.test(left)) {
                const line = offset + (node.sourceSpan?.start?.line ?? 0) + 1;
                problems.push(`${where}:${line}: "${value.trim().replace(/\s+/g, ' ').slice(0, 60)}" is not a message`);
            }
        };
        const parsed = parseTemplate(template, where, { preserveWhitespaces: false });
        for (const error of parsed.errors ?? []) {
            problems.push(`${where}:${offset + (error.span?.start?.line ?? 0) + 1}: the template does not parse: ${error.msg}`);
        }
        walk(parsed.nodes, report, new WeakSet());
    }

    if (problems.length > 0) {
        throw new Failure(`${problems.join('\n')}\n${problems.length} problem(s): template text that is not a message, or a template that does not parse.`);
    }

    console.log('Every template shows its text through messages.');
}

function walk(node, report, seen) {
    if (node === null || typeof node !== 'object') {
        return;
    }

    if (Array.isArray(node)) {
        node.forEach((child) => walk(child, report, seen));
        return;
    }

    switch (node.constructor?.name) {
        case 'Text':
            report(node.value, node);
            break;
        case 'BoundText':
            // the literal text around {{ }}; the expressions are messages or data
            for (const value of node.value?.ast?.strings ?? []) {
                report(value, node);
            }
            break;
        case 'TextAttribute':
            if (READ.has(node.name)) {
                report(node.value, node);
            }
            break;
    }

    // every child node, whatever the parser calls it (an @switch keeps its cases under `groups`)
    for (const [key, value] of Object.entries(node)) {
        if (value !== null && typeof value === 'object' && !SKIPPED.has(key) && !seen.has(value)) {
            seen.add(value);
            walk(value, report, seen);
        }
    }
}

/**
 * Rewrites each component's `protected readonly m = { ... }` to the messages its template calls as `m.key()`, so each
 * lazily loaded page carries only its own text. A component with no such field is left alone.
 */
function templates(check) {
    const stale = [];
    // a file's components share its one field, so it lists the messages each of their templates uses
    const files = new Map();
    for (const { path, source, template } of components()) {
        files.set(path, { source, template: `${files.get(path)?.template ?? ''}\n${template}` });
    }
    for (const [path, { source, template }] of files) {
        const field = FIELD.exec(source)?.[0];
        if (field === undefined) {
            continue;
        }

        const names = [...new Set([...template.matchAll(/\bm\.([A-Za-z_$][\w$]*)\b/g)].map((match) => match[1]))].sort();
        const current = [...field.matchAll(/([A-Za-z_$][\w$]*): m\.\1\b/g)].map((match) => match[1]).sort();
        // only when the messages differ, so a field Prettier has laid out is left alone
        if (current.join() === names.join()) {
            continue;
        }

        stale.push(path);
        if (!check) {
            writeFileSync(path, source.replace(FIELD, `protected readonly m = { ${names.map((name) => `${name}: m.${name}`).join(', ')} };`));
        }
    }

    if (check && stale.length > 0) {
        throw new Failure(`The messages these components give their templates are out of date; run meadowlark-messages templates:\n  ${stale.join('\n  ')}`);
    }

    console.log(check ? 'Every component gives its template the messages it uses.' : `${stale.length} component(s) updated.`);
}

/** The project's settings, and its message files: each with the name its keys start with, when there are several. */
function project() {
    const path = join(options.project, 'settings.json');
    if (!existsSync(path)) {
        throw new Failure(`${path} does not exist; give the inlang project with --project.`);
    }

    const settings = JSON.parse(readFileSync(path, 'utf8'));
    const patterns = [settings['plugin.inlang.messageFormat']?.pathPattern ?? []].flat();
    if (patterns.length === 0) {
        throw new Failure(`${path} names no message files in plugin.inlang.messageFormat.pathPattern.`);
    }

    // a path pattern is relative to the folder that holds the project
    const files = patterns.map((pattern) => ({
        pattern: join(dirname(options.project), pattern),
        name: patterns.length > 1 ? /([^/{}]+)\.json$/.exec(pattern)?.[1] : undefined,
    }));
    const unnamed = files.filter((file) => file.name === undefined && patterns.length > 1);
    if (unnamed.length > 0) {
        throw new Failure(`${path} has several message files, so each needs a name of its own for its keys to start with, not {locale}.json.`);
    }

    return { locales: settings.locales, baseLocale: settings.baseLocale, files };
}

function pathOf(file, locale) {
    return file.pattern.replaceAll('{locale}', locale);
}

function read(file, locale) {
    return JSON.parse(readFileSync(pathOf(file, locale), 'utf8'));
}

function write(file, locale, messages) {
    writeFileSync(pathOf(file, locale), `${JSON.stringify(messages, null, 2)}\n`);
}

/** A file's keys, without its `$schema`. */
function keysOf(messages) {
    return Object.keys(messages).filter((key) => key !== '$schema');
}

/** The file a key belongs in: the only one, or the one with the longest name the key starts with, then an underscore. */
function fileOf(files, key) {
    if (files.length === 1) {
        return files[0];
    }

    const file = files.filter(({ name }) => key.startsWith(`${name}_`)).sort((a, b) => b.name.length - a.name.length)[0];
    if (file === undefined) {
        throw new Failure(`${key} does not start with a message file's name (${files.map(({ name }) => name).join(', ')}).`);
    }

    return file;
}

/** Fails when a key is in a file other than the one its name says. */
function keys() {
    const { locales, files } = project();
    const problems = files.flatMap((file) =>
        locales.flatMap((locale) =>
            keysOf(read(file, locale))
                .filter((key) => {
                    try {
                        return fileOf(files, key) !== file;
                    } catch {
                        return true;
                    }
                })
                .map((key) => `${relative('.', pathOf(file, locale))}: ${key} does not start with ${file.name}_`),
        ),
    );
    if (problems.length > 0) {
        throw new Failure(`${problems.join('\n')}\nA key starts with its file's name, so the file a key is in follows from it.`);
    }

    console.log('Every key is in the file its name starts with.');
}

/** Adds or changes messages in every language at once, refusing any that lack a language the project has. */
function set(source) {
    const { locales, files } = project();
    const given = JSON.parse(readFileSync(source === '-' ? 0 : source, 'utf8'));
    const problems = Object.entries(given).flatMap(([key, values]) => {
        const missing = locales.filter((locale) => values[locale] === undefined);
        const unknown = Object.keys(values).filter((locale) => !locales.includes(locale));
        return [...(missing.length > 0 ? [`${key}: no ${missing.join(', ')}`] : []), ...(unknown.length > 0 ? [`${key}: unknown ${unknown.join(', ')}`] : [])];
    });
    for (const key of Object.keys(given)) {
        fileOf(files, key);
    }
    if (problems.length > 0) {
        throw new Failure(`Nothing written:\n  ${problems.join('\n  ')}`);
    }

    for (const file of files) {
        const keysHere = Object.keys(given).filter((key) => fileOf(files, key) === file);
        if (keysHere.length === 0) {
            continue;
        }

        for (const locale of locales) {
            const messages = read(file, locale);
            for (const key of keysHere) {
                // a new key goes at the end; a changed one keeps its place
                messages[key] = given[key][locale];
            }
            write(file, locale, messages);
        }
    }

    console.log(`${Object.keys(given).length} message(s) set in ${locales.length} language(s).`);
}

/** Removes messages from every language, refusing them all, and writing nothing, if a language lacks one. */
function remove(removed) {
    const { locales, files } = project();
    const changed = new Map();
    for (const key of removed) {
        const file = fileOf(files, key);
        for (const locale of locales) {
            const path = pathOf(file, locale);
            if (!changed.has(path)) {
                changed.set(path, { file, locale, messages: read(file, locale) });
            }

            const { messages } = changed.get(path);
            if (!(key in messages)) {
                throw new Failure(`${key} is not in ${relative('.', path)}; nothing removed.`);
            }

            delete messages[key];
        }
    }

    for (const { file, locale, messages } of changed.values()) {
        write(file, locale, messages);
    }

    console.log(`${removed.length} message(s) removed from ${locales.length} language(s).`);
}

/** Lists the base language's messages that no source file names. */
function unused() {
    const { baseLocale, files } = project();
    const code = globSync(options.sources)
        .map((path) => readFileSync(path, 'utf8'))
        .join('\n');
    const names = files.flatMap((file) => keysOf(read(file, baseLocale))).filter((key) => !new RegExp(`\\b${key}\\b`).test(code));
    console.log(names.length === 0 ? 'Every message is used.' : names.join('\n'));
}
