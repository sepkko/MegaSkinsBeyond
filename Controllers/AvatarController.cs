using MegaSkins.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MegaSkins.Controllers;

[ApiController]
[Route("")]
public class AvatarController : ControllerBase
{
    private readonly ISkinService _skinService;
    private readonly IImageProcessingService _imageProcessingService;
    private readonly RenderCache _renderCache;

    /// <summary><c>?default=404</c> returns 404 for unknown players instead of the default skin.</summary>
    private bool NotFoundIfUnknown => Request.Query["default"].FirstOrDefault() == "404";

    /// <summary>Optional <c>?priority=</c> source order, e.g. 213 tries Ely.by, then Mojang, then TLauncher.</summary>
    private string? Priority => Request.Query["priority"].FirstOrDefault();

    private const string UsernamePattern = @"^[\p{L}0-9\-_.!$%^&*()\[\]:;]+$";

    public AvatarController(ISkinService skinService, IImageProcessingService imageProcessingService, RenderCache renderCache)
    {
        _renderCache = renderCache;
        _skinService = skinService;
        _imageProcessingService = imageProcessingService;
    }

    [HttpGet("avatar/{username}")]
    public async Task<IActionResult> GetAvatar(string username, [FromQuery] int size = 64)
    {
        return await GetAvatarInternal(username, size);
    }

    [HttpGet("avatar/{username}/{size}")]
    [HttpGet("avatar/{username}/{size}.png")]
    [HttpGet("{username}/{size}")]
    [HttpGet("{username}/{size}.png")]
    public async Task<IActionResult> GetAvatarRoute(string username, int size)
    {
        return await GetAvatarInternal(username, size);
    }

    private async Task<IActionResult> GetAvatarInternal(string username, int size)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        if (size < 8 || size > 512)
            return BadRequest("Size must be between 8 and 512.");

        if (TryCached(username) is { } hit)
            return hit;

        var skinBytes = await ResolveSkinBytesAsync(username);
        if (skinBytes == null)
            return NotFound(NotFoundIfUnknown ? "Player not found." : "Could not retrieve a default skin.");

        using var skinImage = Image.Load<Rgba32>(skinBytes);
        using var avatar = _imageProcessingService.GetAvatar(skinImage, size);

        return await PngResult(avatar, username);
    }

    [HttpGet("body/{username}")]
    public async Task<IActionResult> GetBodyFront(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinFront(img, s, isSlim));
    }

    [HttpGet("body/{username}/{size}")]
    [HttpGet("body/{username}/{size}.png")]
    public async Task<IActionResult> GetBodyFrontRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinFront(img, s, isSlim));
    }

    [HttpGet("body/back/{username}")]
    public async Task<IActionResult> GetBodyBack(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinBack(img, s, isSlim));
    }

    [HttpGet("body/back/{username}/{size}")]
    [HttpGet("body/back/{username}/{size}.png")]
    public async Task<IActionResult> GetBodyBackRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetSkinBack(img, s, isSlim));
    }

    [HttpGet("skin/{username}")]
    public async Task<IActionResult> GetSkin(string username)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        var context = await _skinService.GetSkinContextAsync(username, Priority, HttpContext.RequestAborted);
        if (context == null && NotFoundIfUnknown)
            return NotFound("Player not found.");

        var skinBytes = context?.SkinBytes ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);
        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        // Lets clients such as the 3D viewer pick the right arm width instead of guessing from pixels.
        Response.Headers.CacheControl = "public, max-age=300";
        Response.Headers["X-Skin-Model"] = context?.IsSlim == true ? "slim" : "classic";
        return File(skinBytes, "image/png");
    }

    [HttpGet("download/{username}")]
    public async Task<IActionResult> DownloadSkin(string username)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        var skinBytes = await ResolveSkinBytesAsync(username);
        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        return File(skinBytes, "image/png", $"{username}.png");
    }

    [HttpGet("3dpfp/{username}")]
    public async Task<IActionResult> Get3DAvatar(string username, [FromQuery] int size = 256, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.Get3DAvatar(img, s, isSlim));
    }

    [HttpGet("3dpfp/{username}/{size}")]
    [HttpGet("3dpfp/{username}/{size}.png")]
    public async Task<IActionResult> Get3DAvatarRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.Get3DAvatar(img, s, isSlim));
    }

    [HttpGet("bust/{username}")]
    public async Task<IActionResult> GetBust(string username, [FromQuery] int size = 100, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetBust(img, s, isSlim));
    }

    [HttpGet("bust/{username}/{size}")]
    [HttpGet("bust/{username}/{size}.png")]
    public async Task<IActionResult> GetBustRoute(string username, int size, [FromQuery] string? model = null)
    {
        return await RenderSkin(username, size, model, (img, s, isSlim) => _imageProcessingService.GetBust(img, s, isSlim));
    }

    private async Task<IActionResult> RenderSkin(string username, int size, string? model, Func<Image<Rgba32>, int, bool, Image<Rgba32>> renderFunc)
    {
        if (!IsValidUsername(username))
            return BadRequest("Invalid username.");

        if (!_skinService.TryParsePriority(Priority))
            return BadRequest("Invalid priority. Use distinct digits: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix (e.g. ?priority=213).");

        if (size < 8 || size > 512)
            return BadRequest("Size must be between 8 and 512.");

        if (TryCached(username) is { } hit)
            return hit;

        var context = await _skinService.GetSkinContextAsync(username, Priority, HttpContext.RequestAborted);
        if (context == null && NotFoundIfUnknown)
            return NotFound("Player not found.");

        var skinBytes = context?.SkinBytes ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);

        if (skinBytes == null)
            return NotFound("Could not retrieve a default skin.");

        using var skinImage = Image.Load<Rgba32>(skinBytes);

        // ?model=slim|classic wins, then the source's metadata, then the texture itself.
        var isSlim = SkinModelDetector.ParseOverride(model)
                     ?? ((context?.IsSlim ?? false) || SkinModelDetector.LooksSlim(skinImage));
        using var resultImage = renderFunc(skinImage, size, isSlim);

        return await PngResult(resultImage, username);
    }

    /// <summary>Resolves the player's skin, falling back to the default skin when no source knows the name.</summary>
    private async Task<byte[]?> ResolveSkinBytesAsync(string username)
    {
        var skin = await _skinService.GetSkinAsync(username, Priority, HttpContext.RequestAborted);
        if (skin == null && NotFoundIfUnknown)
            return null;

        return skin ?? await _skinService.GetDefaultSkinAsync(HttpContext.RequestAborted);
    }

    internal static bool IsValidUsername(string username)
    {
        return !string.IsNullOrWhiteSpace(username)
               && System.Text.RegularExpressions.Regex.IsMatch(username, UsernamePattern);
    }

    /// <summary>Cache key for the current request: path and query, case-insensitive (usernames are).</summary>
    private string CacheKey => $"{Request.Path}{Request.QueryString}".ToLowerInvariant();

    /// <summary>Serves a previously rendered image for this exact URL, or null on a miss.</summary>
    private IActionResult? TryCached(string username) =>
        _renderCache.TryGet(CacheKey, out var image) && image != null ? ImageResult(image, username) : null;

    private async Task<IActionResult> PngResult(Image<Rgba32> image, string username)
    {
        using var ms = new MemoryStream();
        await image.SaveAsPngAsync(ms);

        var rendered = _renderCache.Add(CacheKey, ms.ToArray());
        return ImageResult(rendered, username);
    }

    /// <summary>Sends the PNG with an ETag; the framework answers a matching If-None-Match with 304.</summary>
    private IActionResult ImageResult(RenderedImage image, string username)
    {
        Response.Headers.CacheControl = "public, max-age=300";
        var imageUrl = $"{Request.Scheme}://{Request.Host}/avatar/{Uri.EscapeDataString(username)}?size=64";
        Response.Headers["Link"] = $"<{imageUrl}>; rel=\"icon\"; type=\"image/png\"";

        return File(image.Png, "image/png", lastModified: null, entityTag: new EntityTagHeaderValue(image.ETag));
    }
}
