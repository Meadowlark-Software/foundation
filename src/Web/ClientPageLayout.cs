namespace Meadowlark.Foundation.Web;

/// <summary>How the client's build lays out its pages in <c>wwwroot</c>, for <c>MapClientPages</c>.</summary>
public enum ClientPageLayout
{
    /// <summary>
    /// A single-page app, such as Angular's build: the page prerendered for a path, such as <c>privacy/index.html</c>,
    /// else <c>index.csr.html</c> or <c>index.html</c> for every other path, which the client's router takes over.
    /// </summary>
    SinglePageApp,

    /// <summary>
    /// A static site that writes one file for each page, such as Astro's <c>build.format: 'file'</c>:
    /// <c>/guides/setup</c> is <c>guides/setup.html</c> and <c>/</c> is <c>index.html</c>. Any other path is answered
    /// 404, with <c>404.html</c> when the build wrote one.
    /// </summary>
    FilePerPage,

    /// <summary>
    /// A static site that writes one folder for each page, such as Astro's default <c>build.format: 'directory'</c>:
    /// <c>/guides/setup</c> is <c>guides/setup/index.html</c> and <c>/</c> is <c>index.html</c>. Any other path is
    /// answered 404, with <c>404.html</c> when the build wrote one.
    /// </summary>
    FolderPerPage,
}
