namespace Meadowlark.Foundation.Web;

/// <summary>Specifies how the client's build lays out its pages in <c>wwwroot</c>.</summary>
public enum ClientPageLayout
{
    /// <summary>
    /// A single-page app, such as Angular's: the page prerendered for a path, such as <c>privacy/index.html</c>, otherwise
    /// <c>index.csr.html</c> or <c>index.html</c>.
    /// </summary>
    SinglePageApp,

    /// <summary>
    /// A static site with one file per page, such as Astro's <c>build.format: 'file'</c>: <c>/guides/setup</c> is
    /// <c>guides/setup.html</c> and <c>/</c> is <c>index.html</c>. Any other path is answered 404, with <c>404.html</c> if
    /// it exists.
    /// </summary>
    FilePerPage,

    /// <summary>
    /// A static site with one folder per page, such as Astro's default <c>build.format: 'directory'</c>:
    /// <c>/guides/setup</c> is <c>guides/setup/index.html</c> and <c>/</c> is <c>index.html</c>. Any other path is answered
    /// 404, with <c>404.html</c> if it exists.
    /// </summary>
    FolderPerPage,
}
