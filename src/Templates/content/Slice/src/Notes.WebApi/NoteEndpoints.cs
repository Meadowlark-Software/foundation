using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Web;
using Meadowlark.Starling.Notes.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Starling.Notes.WebApi;

// Static because extension methods must be.
public static class NoteEndpoints
{
    public static RouteGroupBuilder MapNotes(this IEndpointRouteBuilder api)
    {
        var notes = api.MapGroup("notes").WithTags("Notes");
        notes.MapGet(string.Empty, ListNotes).WithName(nameof(ListNotes));
        notes.MapPost(string.Empty, WriteNote).WithName(nameof(WriteNote));
        return notes;
    }

    // To get the page after another, the client passes that page's `next` as `after`.
    private static async Task<Results<Ok<Page<Note>>, ProblemHttpResult>> ListNotes(
        ClaimsPrincipal user, string? after, INoteService notes, CancellationToken cancellationToken) =>
        (await notes.ListAsync(AuthorOf(user), new PageRequest(after), cancellationToken)).OkOrBadCursor();

    private static async Task<Results<Created<Note>, ValidationProblem>> WriteNote(
        ClaimsPrincipal user, NewNote note, INoteService notes, CancellationToken cancellationToken) =>
        await notes.WriteAsync(AuthorOf(user), note, cancellationToken) switch
        {
            WriteNoteOutcome.Written written => TypedResults.Created($"notes/{written.Note.Id}", written.Note),
            WriteNoteOutcome.Refused refused => Problems.Invalid(("text", refused.Code)),
        };

    // Every endpoint requires a signed-in person. Notes are kept under the person's key, not their name, so two people with
    // the same name never share notes, and a renamed person keeps theirs.
    private static string AuthorOf(ClaimsPrincipal user) => user.RequiredPersonKey();
}
