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

    // The client passes each page's next as after for the page that follows.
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

    // Every endpoint needs a signed-in person, known by the key their sessions and rate limits are, so two people of the
    // same name never share notes, and a renamed one keeps theirs.
    private static string AuthorOf(ClaimsPrincipal user) => user.RequiredPersonKey();
}
