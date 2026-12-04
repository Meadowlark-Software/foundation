import { strings } from '@angular-devkit/core';
import type { Rule } from '@angular-devkit/schematics';
import { apply, applyTemplates, mergeWith, move, url } from '@angular-devkit/schematics';
import { NodePackageInstallTask } from '@angular-devkit/schematics/tasks';

/** What `ng new <name> --collection @meadowlark-software/schematics` takes. */
export interface NgNewOptions {
    /** The client's folder, `angular-app` in a repository made by `dotnet new meadowlark`. */
    readonly name: string;
    /** The product, as named to `dotnet new meadowlark`. */
    readonly product: string;
    /** The first slice, as named to `dotnet new meadowlark`. */
    readonly slice: string;
    /** One of the first slice's items. */
    readonly item: string;
    /** Leaves `npm install` for later. */
    readonly skipInstall: boolean;
}

/**
 * Makes a client in `name`, beside the repository's `openapi/` folder: the shell, a sign-in page, a page for the first
 * slice that lists its items and writes one, and the settings and scripts that build and check it.
 */
export function ngNew(options: NgNewOptions): Rule {
    return (_tree, context) => {
        if (!options.skipInstall) {
            context.addTask(new NodePackageInstallTask({ workingDirectory: options.name }));
        }

        return mergeWith(
            apply(url('./files'), [
                applyTemplates({
                    ...strings,
                    product: options.product,
                    slice: options.slice,
                    item: options.item,
                    // The names dotnet new gives the API, its document and the slice's path, which lower case each name.
                    productLower: options.product.toLowerCase(),
                    sliceLower: options.slice.toLowerCase(),
                    // A file, route and selector name, and a message key, for the slice.
                    sliceFile: strings.dasherize(options.slice),
                    sliceKey: strings.underscore(options.slice),
                    // npm drops a package's .gitignore, so dot files are named __dot__ in it.
                    dot: '.',
                }),
                move(options.name),
            ]),
        );
    };
}
