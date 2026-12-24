import { strings } from '@angular-devkit/core';
import type { Rule } from '@angular-devkit/schematics';
import { apply, applyTemplates, chain, mergeWith, move, schematic, url } from '@angular-devkit/schematics';
import { NodePackageInstallTask } from '@angular-devkit/schematics/tasks';
import { useLineFeeds } from '../line-endings';
import type { SliceOptions } from '../slice/index';

/** Represents the options of `ng new <name> --collection @meadowlark-software/schematics`. */
export interface NgNewOptions {
    /** The client's folder: `angular-app` in a repository made with `dotnet new meadowlark`. */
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
 * Creates a client in the `name` folder, beside the repository's `openapi/` folder. The client has a shell, a sign-in
 * page, the first slice's page, and build and check scripts.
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
                        // dotnet new uses the product in lowercase in the names of the API and its document.
                        productLower: options.product.toLowerCase(),
                        // The root redirects to the first slice's route.
                        sliceFile: strings.dasherize(options.slice),
                        // npm omits .gitignore from a package, so the names of dot files start with __dot__ there.
                        dot: '.',
                    }),
                    useLineFeeds(),
                    move(options.name),
                ]),
            ),
            schematic('slice', firstSlice),
        ]);
    };
}
