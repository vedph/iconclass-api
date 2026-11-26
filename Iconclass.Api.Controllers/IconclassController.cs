using Fusi.Tools.Data;
using Iconclass.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Iconclass endpoints for parsing and building identifiers.
/// All the data endpoints return 503 until the data are ready.
/// </summary>
[ApiController]
[Route("api/iconclass")]
public sealed class IconclassController : ControllerBase
{
    private readonly IconclassService _service;
    private readonly IconclassStatus _status;

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassController"/>
    /// class.
    /// </summary>
    /// <param name="service">The Iconclass service.</param>
    /// <param name="status">The data status.</param>
    public IconclassController(IconclassService service,
        IconclassStatus status)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _status = status ?? throw new ArgumentNullException(nameof(status));
    }

    private ObjectResult NotReady() =>
        Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            title: $"Iconclass data not available ({_status.State})",
            detail: _status.Message);

    /// <summary>
    /// Gets the status of the Iconclass data (also available while
    /// initializing).
    /// </summary>
    /// <returns>Status.</returns>
    [HttpGet("status")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IconclassStatusModel> GetStatus() => Ok(
        new IconclassStatusModel
        {
            State = _status.State,
            Message = _status.Message,
            Since = _status.Since,
            Metadata = _status.Metadata
        });

    /// <summary>
    /// Gets the languages available in the Iconclass data.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Languages.</returns>
    [HttpGet("languages")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IList<IcoLanguage>>> GetLanguages(
        CancellationToken cancel)
    {
        if (!_status.IsReady) return NotReady();
        return Ok(await _service.GetLanguagesAsync(cancel));
    }

    /// <summary>
    /// Gets the root classes (divisions 0-9), with their texts in the
    /// requested language. This is the starting point of the builder.
    /// </summary>
    /// <param name="language">The language (default: en).</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Roots.</returns>
    [HttpGet("roots")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IList<IcoLookupEntry>>> GetRoots(
        [FromQuery, MaxLength(8)] string? language, CancellationToken cancel)
    {
        if (!_status.IsReady) return NotReady();
        return Ok(await _service.GetRootsAsync(language, cancel));
    }

    /// <summary>
    /// Parses the specified Iconclass identifier (single or compound with
    /// <c>:</c>), returning all its segments with texts in the requested
    /// language. Validity and errors are in the result.
    /// </summary>
    /// <param name="id">The identifier (e.g. <c>25F23(LION)(+12)</c>).
    /// Remember to URL-encode it (<c>+</c> is <c>%2B</c>).</param>
    /// <param name="language">The language (default: en).</param>
    /// <param name="wikidata">True to show Wikidata labels for Wikidata IDs
    /// used as free bracket values (e.g. <c>11H(wd:Q42)</c>) in texts.
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Parse result.</returns>
    [HttpGet("parse")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IcoParseResult>> Parse(
        [FromQuery, Required, MaxLength(500)] string id,
        [FromQuery, MaxLength(8)] string? language,
        [FromQuery] bool wikidata, CancellationToken cancel)
    {
        if (!_status.IsReady) return NotReady();
        return Ok(await _service.ParseAsync(id, language, wikidata, cancel));
    }

    /// <summary>
    /// Looks up the specified page of notations or keys which can be
    /// appended to the identifier being built, optionally filtered by a
    /// portion of their label.
    /// </summary>
    /// <param name="model">The query parameters.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page of entries; each entry's <c>notation</c> is the new
    /// identifier resulting from picking it. 400 if the current identifier
    /// is not valid.</returns>
    [HttpGet("lookup")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DataPage<IcoLookupEntry>>> Lookup(
        [FromQuery] IconclassLookupBindingModel model,
        CancellationToken cancel)
    {
        if (!_status.IsReady) return NotReady();

        DataPage<IcoLookupEntry>? page = await _service.LookupAsync(
            model.ToRequest(), cancel);
        if (page == null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid identifier",
                detail: $"The identifier '{model.Id}' is not valid; " +
                "use the parse endpoint for details.");
        }
        return Ok(page);
    }
}

/// <summary>
/// The status of the Iconclass data.
/// </summary>
public class IconclassStatusModel
{
    /// <summary>
    /// The state.
    /// </summary>
    public IconclassState State { get; set; }

    /// <summary>
    /// The state message.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// The time of the last state change (UTC).
    /// </summary>
    public DateTime Since { get; set; }

    /// <summary>
    /// The metadata of the imported data, when available.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Metadata { get; set; }
}
