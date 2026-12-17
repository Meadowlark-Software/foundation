import { strings } from '@angular-devkit/core';
import type { Rule } from '@angular-devkit/schematics';
import { apply, applyTemplates, chain, mergeWith, move, schematic, url } from '@angular-devkit/schematics';
import { NodePackageInstallTask } from '@angular-devkit/schematics/tasks';
import type { SliceOptions } from '../slice/index';

/** Represents the options of `ng new <name> --collection @meadowlark-software/schematics`. */
export interface NgNewOptions {
    /** The client's folder, `angular-app` in a repository made by `dotnet new meadowlark`. */
    readonly name: string;
    /** The product's name, as given to `dotnet new meadowlark`. */
    readonly product: string;
    /** The first slice's name, as given to `dotnet new meadowlark`. */
    readonly slice: string;
    /** The name of one of the first slice's items. */
    readonly item: string;
    /** Whether to skip `npm install`. */
    readonly skipInstall: boolean;
}

/**
 * Creates a client in the `name` folder, beside the repository's `openapi/` folder, with its shell, sign-in page, first
 * slice's page, and build and check scripts.
 *
 * @param options - The schematic's options.
 * @returns The rule that creates the client.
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
