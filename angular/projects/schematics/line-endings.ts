import type { Rule } from '@angular-devkit/schematics';

/**
 * Gives every file LF line endings, which the client's Prettier settings require. `applyTemplates` writes the
 * system's line endings, which are CRLF on Windows.
 *
 * @returns The rule that changes the files.
 */
export function useLineFeeds(): Rule {
    return (tree) => {
        tree.visit((path) => {
            tree.overwrite(path, tree.readText(path).replaceAll('\r\n', '\n'));
        });
    };
}
