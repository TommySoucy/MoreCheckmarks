using MoreCheckmarks.Rules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Utils;

namespace MoreCheckmarks;

[Injectable]
public class CustomStaticRouter(JsonUtil jsonUtil, NeedsService needsService, ISptLogger<CustomStaticRouter> logger)
    : StaticRouter(
        jsonUtil,
        [
            new RouteAction(
                "/MoreCheckmarksRoutes/needs",
                (url, info, sessionId, output, cancellationToken) =>
                    new ValueTask<object>(Needs(needsService, logger, sessionId))
            )
        ])
{
    private static string Needs(NeedsService needsService, ISptLogger<CustomStaticRouter> logger, MongoId sessionId)
    {
        try
        {
            return NeedsPayload.ToJson(needsService.Build(sessionId));
        }
        catch (Exception ex)
        {
            logger.Error($"MoreCheckmarks: could not collect the needs: {ex}");
            return "{}";
        }
    }
}
