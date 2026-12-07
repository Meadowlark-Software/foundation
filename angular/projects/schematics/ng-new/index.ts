import { strings } from '@angular-devkit/core';
import type { Rule } from '@angular-devkit/schematics';
import { apply, applyTemplates, chain, mergeWith, move, schematic, url } from '@angular-devkit/schematics';
import { NodePackageInstallTask } from '@angular-devkit/schematics/tasks';
import type { SliceOptions } from '../slice/index';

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
 * Makes a client in `name`, beside the repository's `openapi/` folder: the shell, a sign-in page, the first slice's page,
 * made by the `slice` schematic, and the settings and scripts that build and check it.
 */
export function ngNew(options: NgNewOptions): Rule {
    return (_tree, context) => {
        if (!options.skipInstall) {
            context.addTask(new NodePackageInstallTask({ workingDirectory: options.name }));
        }

        const firstSlice: SliceOptions = { path: options.name, slice: options.slice, item: options.item };
        return chain([
            mergeWith(
                apply(url('./files'), [
                    applyTemplates({
                        ...strings,
                        product: options.product,
                        // The names dotnet new gives the API and its document, which lower case the product.
                        productLower: options.product.toLowerCase(),
                        // The first slice's route, which the root redirects to.
                        sliceFile: strings.dasherize(options.slice),
                        // npm drops a package's .gitignore, so dot files are named __dot__ in it.
                        dot: '.',
                    }),
                    move(options.name),
                ]),
            ),
            schematic('slice', firstSlice),
        ]);
    };
}
