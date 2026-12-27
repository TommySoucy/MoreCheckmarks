using MoreCheckmarks.Rules;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Utils;

namespace MoreCheckmarks;

[Injectable]
public class CustomStaticRouter(
    JsonUtil jsonUtil,
    NeedsService needsService,
    DetailsService detailsService,
    ISptLogger<CustomStaticRouter> logger)
    : StaticRouter(
        jsonUtil,
        [
            new RouteAction(
                "/MoreCheckmarksRoutes/needs",
                (url, info, sessionId, output, cancellationToken) =>
                    Answer("needs", logger, () => NeedsPayload.ToJson(needsService.Build(sessionId)))
            ),
            new RouteAction(
                "/MoreCheckmarksRoutes/details",
                (url, info, sessionId, output, cancellationToken) =>
                    Answer("details", logger, () => DetailsPayload.ToJson(detailsService.Build(sessionId)))
            )
        ])
{
    private static ValueTask<object> Answer(string what, ISptLogger<CustomStaticRouter> logger, Func<string> collect)
    {
        try
        {
            return new ValueTask<object>(collect());
        }
        catch (Exception ex)
        {
            logger.Error($"MoreCheckmarks: could not collect the {what}: {ex}");
            return new ValueTask<object>("{}");
        }
    }
}
