using System.Text;
using Microsoft.Extensions.FileProviders;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Contracts.Logging;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Diy;
using YGOProSharp.Engines.Native;
using YGOProSharp.Host.Mcp;
using YGOProSharp.Host.Services;
using YGOProSharp.Host.Tcp;

bool mcpStdioMode = args.Contains("--mcp-stdio", StringComparer.OrdinalIgnoreCase);

var builder = WebApplication.CreateBuilder(args);
if (mcpStdioMode)
{
    builder.Logging.ClearProviders();
}

if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://127.0.0.1:7912");
}

builder.Services.AddSingleton<CardCatalogStore>();
builder.Services.AddSingleton<PublishedScriptOverlayStore>();
builder.Services.AddSingleton<HostScriptCatalog>();
builder.Services.AddSingleton<HostRoomDirectory>();
builder.Services.AddSingleton<HostRoomSessionHub>();
builder.Services.AddSingleton<DiyWorkingCopyService>();
builder.Services.AddSingleton<McpServerDispatcher>();
if (!mcpStdioMode)
{
    builder.Services.AddSingleton<YgoClassicTcpServer>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<YgoClassicTcpServer>());
}

var app = builder.Build();
AppLog.Configure(app.Services.GetRequiredService<ILoggerFactory>());
HostAssetBootstrap.InitializeCatalog(
    app.Services.GetRequiredService<CardCatalogStore>(),
    app.Configuration,
    app.Environment.ContentRootPath,
    app.Services.GetRequiredService<HostScriptCatalog>(),
    app.Environment.IsProduction());

if (mcpStdioMode)
{
    var dispatcher = app.Services.GetRequiredService<McpServerDispatcher>();
    await McpStdioTransportHost.RunAsync(dispatcher, Console.OpenStandardInput(), Console.OpenStandardOutput(), app.Lifetime.ApplicationStopping);
    return;
}

app.UseWebSockets();
app.Use(async (context, next) =>
{
    string? origin = context.Request.Headers.Origin.FirstOrDefault();
    if (!HostOriginGuard.IsAllowedOrigin(origin, context.Request.Host.Value))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync("{\"code\":\"origin_forbidden\",\"message\":\"禁止跨站来源访问本机服务。\"}", context.RequestAborted);
        return;
    }

    await next();
});

static IResult ApiError(int statusCode, string code, string message, string? field = null) =>
    Results.Json(new { code, message, field }, statusCode: statusCode);

static bool IsCoreAvailable(DuelCoreKind coreKind) => coreKind switch
{
    DuelCoreKind.EgoManaged => true,
    _ => NativeDuelEngineCatalog.TryResolveLibraryPath(coreKind) is not null,
};

var api = app.MapGroup("/api");

api.MapGet("/system/status", (CardCatalogStore catalogStore) =>
{
    var engines = NativeDuelEngineCatalog.Descriptors
        .Select(d =>
        {
            bool ok = NativeDuelEngineCatalog.TryResolveLibraryPath(d.CoreKind) is not null;
            return new
            {
                id = d.ApiEngineId,
                available = ok,
                reason = ok ? (string?)null : "当前平台未找到对应原生运行库",
            };
        })
        .Append(new { id = "ego", available = true, reason = (string?)null })
        .ToArray();

    return Results.Ok(new
    {
        version = "2.0.0-m6",
        snapshotId = catalogStore.Current.SnapshotId,
        engines,
    });
});

api.MapGet("/cards", (string? q, int? limit, string? cursor, CardCatalogStore catalogStore) =>
{
    CardSearchResult result = CardCatalogSearch.Execute(catalogStore.Current, q, limit ?? CardCatalogSearch.DefaultLimit, cursor);
    return result.Status switch
    {
        CardSearchStatus.SnapshotChanged => ApiError(StatusCodes.Status409Conflict, "snapshot_changed", "卡库快照已更新，请从首页重新检索。", "cursor"),
        CardSearchStatus.InvalidCursor => ApiError(StatusCodes.Status400BadRequest, "invalid_cursor", "分页游标无效或与查询词不匹配。", "cursor"),
        _ => Results.Ok(new { snapshotId = result.SnapshotId, items = result.Items, nextCursor = result.NextCursor }),
    };
});

api.MapGet("/rooms", (HostRoomDirectory rooms) => Results.Ok(new { items = rooms.ListRooms() }));

api.MapPost("/rooms", (CreateRoomRequestDto request, HostRoomDirectory rooms) =>
{
    var (admission, status, code, msg, field) = rooms.TryCreateRoom(request, IsCoreAvailable);
    return admission is not null
        ? Results.Json(admission, statusCode: StatusCodes.Status201Created)
        : ApiError(status, code!, msg!, field);
});

api.MapPost("/rooms/{roomId}/join", (string roomId, JoinRoomRequestDto request, HostRoomDirectory rooms) =>
{
    var (admission, status, code, msg) = rooms.TryJoinRoom(roomId, request.Role);
    return admission is not null ? Results.Ok(admission) : ApiError(status, code!, msg!);
});

api.MapPost("/rooms/{roomId}/bot", async (string roomId, AddBotRequestDto? request, HostRoomDirectory rooms, HostRoomSessionHub hub, CardCatalogStore catalogStore, CancellationToken ct) =>
{
    DeckList botDeck = hub.BuildStarterDeck(catalogStore.Current, "bot-starter", "EgoBot Starter");
    var (room, status, code, msg) = rooms.TryAddBot(roomId, request?.Name, botDeck);
    if (room is null)
    {
        return ApiError(status, code!, msg!);
    }

    await hub.BroadcastRoomStateAsync(roomId, "已添加声明式机器人席位。", ct);
    return Results.Ok(new { room });
});

api.MapGet("/diy/components", () => Results.Ok(DiyBlueprintPreviewService.Dictionary));

api.MapPost("/diy/preview", (PreviewRequestDto request) =>
{
    var (preview, status, code, msg) = DiyBlueprintPreviewService.Evaluate(request);
    return preview is not null ? Results.Ok(preview) : ApiError(status, code!, msg!);
});

api.MapPost("/diy/copies", (CreateWorkingCopyRequestDto request, DiyWorkingCopyService copies) =>
{
    var (copy, status, code, msg, field) = copies.CreateCopy(request);
    return copy is not null
        ? Results.Json(copy, statusCode: StatusCodes.Status201Created)
        : ApiError(status, code!, msg!, field);
});

api.MapPut("/diy/copies/{copyId}/cards/{code}", (string copyId, uint code, PutCardDraftRequestDto request, DiyWorkingCopyService copies) =>
{
    var (copy, status, errCode, msg, field) = copies.PutCardBlueprint(copyId, code, request);
    return copy is not null ? Results.Ok(copy) : ApiError(status, errCode!, msg!, field);
});

api.MapPut("/diy/copies/{copyId}/archive", async (HttpRequest httpRequest, string copyId, DiyWorkingCopyService copies) =>
{
    if (!httpRequest.HasFormContentType)
    {
        return ApiError(StatusCodes.Status400BadRequest, "invalid_content_type", "归档上传须使用 multipart/form-data。");
    }

    IFormCollection form = await httpRequest.ReadFormAsync(httpRequest.HttpContext.RequestAborted);
    string? revision = form["revision"].FirstOrDefault();
    IFormFile? file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
    if (file is null)
    {
        return ApiError(StatusCodes.Status400BadRequest, "missing_file", "缺少上传归档文件字段 file。", "file");
    }

    if (file.Length > ArchiveValidator.MaxArchiveCompressedBytes)
    {
        return ApiError(StatusCodes.Status413PayloadTooLarge, "archive_too_large", "归档体积超出安全上限。", "file");
    }

    await using Stream stream = file.OpenReadStream();
    var (result, status, errCode, msg, field) = copies.PutArchive(copyId, revision, stream);
    return result is not null ? Results.Ok(result) : ApiError(status, errCode!, msg!, field);
});

api.MapPost("/diy/copies/{copyId}/preflight", (string copyId, PreflightRequestDto request, DiyWorkingCopyService copies) =>
{
    var (result, status, errCode, msg, field) = copies.Preflight(copyId, request);
    return result is not null ? Results.Ok(result) : ApiError(status, errCode!, msg!, field);
});

api.MapPost("/diy/copies/{copyId}/publish", (string copyId, PublishRequestDto request, DiyWorkingCopyService copies) =>
{
    var (result, status, errCode, msg, field) = copies.Publish(copyId, request);
    return result is not null ? Results.Ok(result) : ApiError(status, errCode!, msg!, field);
});

api.MapDelete("/diy/copies/{copyId}", (string copyId, DiyWorkingCopyService copies) =>
    copies.DeleteCopy(copyId)
        ? Results.NoContent()
        : ApiError(StatusCodes.Status404NotFound, "copy_not_found", "目标工作副本不存在或已释放。", "copyId"));

api.MapPost("/sandbox/run", (SandboxRunRequestDto request, CardCatalogStore catalogStore, PublishedScriptOverlayStore scriptOverlays) =>
{
    var (response, status, code, msg, field) = SandboxDifferentialRunner.Run(request, catalogStore.Current, scriptOverlays.Current);
    return response is not null ? Results.Ok(response) : ApiError(status, code!, msg!, field);
});

app.MapPost("/mcp", async (HttpRequest httpRequest, McpServerDispatcher dispatcher) =>
{
    using var reader = new StreamReader(httpRequest.Body, Encoding.UTF8);
    string body = await reader.ReadToEndAsync(httpRequest.HttpContext.RequestAborted);
    string responseJson = dispatcher.HandleJsonRpcLine(body);
    return string.IsNullOrEmpty(responseJson)
        ? Results.StatusCode(StatusCodes.Status202Accepted)
        : Results.Content(responseJson, "application/json", Encoding.UTF8);
});

app.Map("/ws/rooms/{roomId}", (HttpContext context, string roomId, HostRoomSessionHub hub) =>
    hub.HandleWebSocketAsync(context, roomId));

string? webDistRoot = ResolveWebDistDirectory(app.Environment.ContentRootPath);
if (webDistRoot is not null)
{
    var fileProvider = new PhysicalFileProvider(webDistRoot);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
    app.MapFallback(async context =>
    {
        if (!HttpMethods.IsGet(context.Request.Method) ||
            context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.StartsWithSegments("/ws", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(Path.Combine(webDistRoot, "index.html"), context.RequestAborted);
    });
}

await app.RunAsync();

static string? ResolveWebDistDirectory(string contentRoot)
{
    string[] candidates =
    [
        Path.Combine(contentRoot, "wwwroot"),
        Path.GetFullPath(Path.Combine(contentRoot, "..", "..", "web", "dist")),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "web", "dist")),
    ];

    foreach (string dir in candidates)
    {
        if (File.Exists(Path.Combine(dir, "index.html")))
        {
            return dir;
        }
    }

    return null;
}

public partial class Program;
