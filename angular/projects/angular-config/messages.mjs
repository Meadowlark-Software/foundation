#!/usr/bin/env node
// Checks and changes a client's Paraglide messages. Run it from the client's folder.
import { existsSync, globSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, relative, sep } from 'node:path';
import { parseArgs } from 'node:util';

const USAGE = `usage: meadowlark-messages <command> [options]

  check                     Runs text, templates --check, and keys.
  text                      Fails if a template shows text that is not a message.
  templates [--check]       Updates each component's \`protected readonly m = { ... }\` to list the messages its
                            template uses. With --check, writes nothing and fails if one is out of date.
  keys                      Fails if a key does not start with its file's name, when there are several files.
  set <file.json | ->       Adds or changes messages in every language, from a file or standard input (-), as
                            { "key": { "en": "...", ... }, ... }.
  remove <key> ...          Removes messages from every language.
  unused                    Lists the messages that no source file uses.

  --project <folder>        The inlang project. The default is ./project.inlang.
  --components <glob>       The component files; .spec.ts files are excluded. The default is src/app/**/*.ts.
  --sources <glob>          The files that unused searches. The default is src/app/**/*.{ts,html}.
  --allow <pattern>         A regular expression for text that is the same in every language, such as the
                            product's name. Repeat the option for each pattern.`;

/** The attributes a user reads or hears. */
const READ = new Set(['title', 'placeholder', 'alt', 'aria-label', 'aria-description', 'label']);

/** Two letters in a row, in any script. Symbols, numbers, and punctuation are not words. */
const WORD = /\p{L}{2}/u;

/** The field that lists the messages a component's template uses, as `templates` writes it. */
const FIELD = /protected readonly m = \{[^}]*\};/s;

/** An inline template, in backticks or quotes, or the path of a template file. */
const TEMPLATE = /\b(?:template:\s*(`(?:[^`\\]|\\.)*`|'(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*")|templateUrl:\s*(['"])(.*?)\2)/s;

/** The properties of template nodes that hold no template text: source spans and expressions. */
const SKIPPED = new Set(['sourceSpan', 'startSourceSpan', 'endSourceSpan', 'keySpan', 'valueSpan', 'nameSpan', 'i18n', 'handler', 'value', 'expression']);

/** Represents a problem the user can fix. It is printed without a stack trace, and the exit code is 1. */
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

/** Returns a path with forward slashes, so that the output is the same on every system. */
function portable(path) {
    return path.split(sep).join('/');
}

/** Returns a string literal's text, with its escapes resolved. */
function unquote(literal) {
    const escapes = { n: '\n', r: '\r', t: '\t' };
    return literal.slice(1, -1).replace(/\\(.)/gs, (_escape, character) => escapes[character] ?? character);
}

/**
 * Returns each component, ordered by file and then by position in it, with its template and the number of lines before
 * the template in its file.
 *
 * @throws Failure if a component's template is not a string literal, or its file does not exist.
 */
function components() {
    return globSync(options.components, { exclude: (path) => path.endsWith('.spec.ts') })
        .map(portable)
        .sort()
        .flatMap((path) => {
            const source = readFileSync(path, 'utf8');
            const starts = [...source.matchAll(/@Component\s*\(/g)].map((match) => match.index);
            return starts.map((start, index) => {
                const decorator = source.slice(start, starts[index + 1] ?? source.length);
                const found = TEMPLATE.exec(decorator);
                const line = (at) => source.slice(0, at).split('\n').length;
                if (found === null) {
                    throw new Failure(`${path}:${line(start)}: the component must set template or templateUrl to a string literal.`);
                }

                if (found[1] !== undefined) {
                    const at = start + found.index + found[0].indexOf(found[1]);
                    return { path, source, template: unquote(found[1]), where: path, offset: line(at) - 1 };
                }

                const file = portable(join(dirname(path), found[3]));
                if (!existsSync(file)) {
                    throw new Failure(`${path}:${line(start + found.index)}: the template ${file} does not exist.`);
                }

                return { path, source, template: readFileSync(file, 'utf8'), where: file, offset: 0 };
            });
        });
}

/** Fails if a template shows text that is not a message: between tags, around an interpolation, or in an attribute in `READ`. */
async function text() {
    // Angular's own compiler sees what Angular renders. It is loaded here so the other commands do not need Angular.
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
        throw new Failure(`${problems.join('\n')}\nFound ${problems.length} problem(s) in the templates.`);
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
            // This is the literal text around {{ }}. The expressions are messages or data.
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

    // Visit every child node, whatever its property is called. For example, an @switch keeps its cases in `groups`.
    for (const [key, value] of Object.entries(node)) {
        if (value !== null && typeof value === 'object' && !SKIPPED.has(key) && !seen.has(value)) {
            seen.add(value);
            walk(value, report, seen);
        }
    }
}

/**
 * Rewrites each component's `protected readonly m = { ... }` to list the messages its template calls as `m.key()`, so
 * each lazy-loaded page includes only its own text. A component without the field is unchanged.
 */
function templates(check) {
    const stale = [];
    // The components in a file share its one field, so it lists the messages that all their templates use.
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
        // Rewrite only when the messages differ, to keep the formatting Prettier gave the field.
        if (current.join() === names.join()) {
            continue;
        }

        stale.push(path);
        if (!check) {
            writeFileSync(path, source.replace(FIELD, `protected readonly m = { ${names.map((name) => `${name}: m.${name}`).join(', ')} };`));
        }
    }

    if (check && stale.length > 0) {
        throw new Failure(
            `The m objects of these components do not match their templates. To update them, run meadowlark-messages templates:\n  ${stale.join('\n  ')}`,
        );
    }

    console.log(check ? "Every component's m object matches its template." : `${stale.length} component(s) updated.`);
}

/** Returns the project's locales and message files. When there are several files, each has the name its keys start with. */
function project() {
    const path = portable(join(options.project, 'settings.json'));
    if (!existsSync(path)) {
        throw new Failure(`${path} does not exist. Specify the inlang project with --project.`);
    }

    const settings = JSON.parse(readFileSync(path, 'utf8'));
    const patterns = [settings['plugin.inlang.messageFormat']?.pathPattern ?? []].flat();
    if (patterns.length === 0) {
        throw new Failure(`${path} names no message files in plugin.inlang.messageFormat.pathPattern.`);
    }

    // A path pattern is relative to the folder that holds the project.
    const files = patterns.map((pattern) => ({
        pattern: join(dirname(options.project), pattern),
        name: patterns.length > 1 ? /([^/{}]+)\.json$/.exec(pattern)?.[1] : undefined,
    }));
    const unnamed = files.filter((file) => file.name === undefined && patterns.length > 1);
    if (unnamed.length > 0) {
        throw new Failure(
            `${path} lists several message files, but not all have a fixed name. Name each file for the prefix of its keys, such as {locale}/orders.json.`,
        );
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

/** Returns a file's keys, without `$schema`. */
function keysOf(messages) {
    return Object.keys(messages).filter((key) => key !== '$schema');
}

/** Returns the file a key belongs in: the only one, or the one with the longest name that the key starts with, followed by an underscore. */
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

/** Fails if a key is not in the file it belongs in. */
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
                .map((key) => `${portable(relative('.', pathOf(file, locale)))}: ${key} does not belong in this file.`),
        ),
    );
    if (problems.length > 0) {
        throw new Failure(`${problems.join('\n')}\nEach key must start with its file's name and an underscore. If several file names match, use the longest.`);
    }

    console.log('Every key is in the file its name starts with.');
}

/** Adds or changes messages in every language. Writes nothing if a message lacks a language or has an unknown one. */
function set(source) {
    const { locales, files } = project();
    const given = JSON.parse(readFileSync(source === '-' ? 0 : source, 'utf8'));
    const problems = Object.entries(given).flatMap(([key, values]) => {
        const missing = locales.filter((locale) => values[locale] === undefined);
        const unknown = Object.keys(values).filter((locale) => !locales.includes(locale));
        return [
            ...(missing.length > 0 ? [`${key}: missing ${missing.join(', ')}`] : []),
            ...(unknown.length > 0 ? [`${key}: unknown ${unknown.join(', ')}`] : []),
        ];
    });
    for (const key of Object.keys(given)) {
        fileOf(files, key);
    }
    if (problems.length > 0) {
        throw new Failure(`No messages were set, because these have missing or unknown languages:\n  ${problems.join('\n  ')}`);
    }

    for (const file of files) {
        const keysHere = Object.keys(given).filter((key) => fileOf(files, key) === file);
        if (keysHere.length === 0) {
            continue;
        }

        for (const locale of locales) {
            const messages = read(file, locale);
            for (const key of keysHere) {
                // A new key goes at the end, and a changed key keeps its position.
                messages[key] = given[key][locale];
            }
            write(file, locale, messages);
        }
    }

    console.log(`${Object.keys(given).length} message(s) set in ${locales.length} language(s).`);
}

/** Removes messages from every language. Writes nothing if a language lacks one of them. */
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
                throw new Failure(`${key} is not in ${portable(relative('.', path))}. No messages were removed.`);
            }

            delete messages[key];
        }
    }

    for (const { file, locale, messages } of changed.values()) {
        write(file, locale, messages);
    }

    console.log(`${removed.length} message(s) removed from ${locales.length} language(s).`);
}

/** Lists the base language's messages that no source file uses. */
function unused() {
    const { baseLocale, files } = project();
    const code = globSync(options.sources)
        .map((path) => readFileSync(path, 'utf8'))
        .join('\n');
    const names = files.flatMap((file) => keysOf(read(file, baseLocale))).filter((key) => !new RegExp(`\\b${key}\\b`).test(code));
    console.log(names.length === 0 ? 'Every message is used.' : names.join('\n'));
}
