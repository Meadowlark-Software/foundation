import { strings } from '@angular-devkit/core';
import type { Rule, Tree } from '@angular-devkit/schematics';
import { SchematicsException, apply, applyTemplates, chain, mergeWith, move, url } from '@angular-devkit/schematics';
import { useLineFeeds } from '../line-endings';

/** Represents the options of `ng generate @meadowlark-software/schematics:slice`. */
export interface SliceOptions {
    /** The client's folder, relative to the workspace, or an empty string when run in the client. */
    readonly path: string;
    /** The slice's name, as given to `dotnet new meadowlark-slice`, such as `Invoices`. */
    readonly slice: string;
    /** The name of one of the slice's items, such as `Invoice`. */
    readonly item: string;
}

/** The declaration in `src/app/slices.ts` that the schematic adds each slice's page to. */
const PAGES_DECLARATION = 'export const slicePages: readonly SlicePage[] = [';

/**
 * Adds a slice's page to a client made by `ng-new`: the page, its client service, and its tests in `src/app/<slice>/`,
 * its messages in `messages/en.json`, and its entry in `src/app/slices.ts`.
 *
 * @param options - The schematic's options.
 * @returns The rule that adds the page.
 * @throws `SchematicsException` if the client already has the slice's page or messages, or was not made by `ng-new`.
 */
export function slice(options: SliceOptions): Rule {
    return (tree) => {
        const root = options.path === '' ? '' : `${options.path}/`;
        const sliceFile = strings.dasherize(options.slice);
        const sliceKey = strings.underscore(options.slice);
        if (tree.exists(`${root}src/app/${sliceFile}/${sliceFile}-page.ts`)) {
            throw new SchematicsException(`The client already has the ${options.slice} slice's page, in ${root}src/app/${sliceFile}/.`);
        }

        return chain([
            mergeWith(
                apply(url('./files'), [
                    applyTemplates({
                        ...strings,
                        slice: options.slice,
                        item: options.item,
                        // dotnet new uses the names in lowercase in the API's document and the slice's path.
                        productLower: productLowerOf(tree, root),
                        sliceLower: options.slice.toLowerCase(),
                        sliceFile,
                        sliceKey,
                    }),
                    useLineFeeds(),
                    move(`${root}src/app`),
                ]),
            ),
            addMessages(`${root}messages/en.json`, options.slice, sliceKey),
            addPage(`${root}src/app/slices.ts`, options.slice, sliceFile, sliceKey),
        ]);
    };
}

/** Returns the product's name in lowercase, from the client's package name, `<product>-app`. */
function productLowerOf(tree: Tree, root: string): string {
    const path = `${root}package.json`;
    const manifest = tree.readJson(path) as { readonly name?: unknown };
    const name = typeof manifest.name === 'string' ? manifest.name : '';
    if (!name.endsWith('-app')) {
        throw new SchematicsException(`The name in ${path} is ${JSON.stringify(manifest.name)}. Set it to "<product>-app", as ng-new does.`);
    }

    return name.slice(0, -'-app'.length);
}

function addMessages(path: string, slice: string, key: string): Rule {
    return (tree) => {
        const messages = tree.readJson(path) as Record<string, unknown>;
        const added: Readonly<Record<string, string>> = {
            [`${key}_title`]: slice,
            [`${key}_loading`]: 'Loading…',
            [`${key}_failed`]: 'These could not be loaded. Try again in a moment.',
            [`${key}_more`]: 'Show more',
            [`${key}_none`]: 'There are none yet.',
            [`${key}_written`]: 'Written {ago}',
            [`${key}_text_label`]: 'Text',
            [`${key}_text_required`]: 'Write something first.',
            [`${key}_text_too_long`]: 'That is too long.',
            [`${key}_write`]: 'Write',
            [`${key}_write_failed`]: 'It could not be written. Try again in a moment.',
        };
        const taken = Object.keys(added).filter((name) => name in messages);
        if (taken.length > 0) {
            throw new SchematicsException(`${path} already has messages for the ${slice} slice: ${taken.join(', ')}.`);
        }

        tree.overwrite(path, `${JSON.stringify({ ...messages, ...added }, null, 2)}\n`);
    };
}

function addPage(path: string, slice: string, file: string, key: string): Rule {
    return (tree) => {
        const text = tree.readText(path);
        const start = text.indexOf(PAGES_DECLARATION);
        const end = start < 0 ? -1 : text.indexOf('];', start);
        if (end < 0) {
            throw new SchematicsException(`${path} has no "${PAGES_DECLARATION} ... ];" to add the ${slice} page to.`);
        }

        const before = text.slice(0, end);
        const page = [
            '    {',
            `        path: '${file}',`,
            `        title: () => m.${key}_title(),`,
            `        load: async () => (await import('./${file}/${file}-page')).${strings.classify(slice)}Page,`,
            '    },',
            '',
        ].join('\n');
        tree.overwrite(path, `${before}${before.endsWith('[') ? '\n' : ''}${page}${text.slice(end)}`);
    };
}
