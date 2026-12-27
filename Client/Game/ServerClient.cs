using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MoreCheckmarks.Rules;
using SPTushonka.Common.Http;

namespace MoreCheckmarks.Game
{
    /// <summary>Asks the server half for its needs without making the game wait.</summary>
    internal static class ServerClient
    {
        private const string Route = "/MoreCheckmarksRoutes/needs";
        private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

        /// <param name="Payload">Null when it failed. <paramref name="Error"/> says why then.</param>
        public readonly record struct Answer(int Number, NeedsPayload Payload, string Error);

        /// <summary>SPT's client, without the error it logs for every single try.</summary>
        private sealed class QuietClient : Client
        {
            public QuietClient() : base(RequestHandler.Host, RequestHandler.SessionId, 0)
            {
            }

            public Task<byte[]> Get(string path) => SendAsync(HttpMethod.Get, path, null);
        }

        // This mode does not keep an exception, so the next try can make the client after all.
        private static readonly Lazy<QuietClient> Http =
            new Lazy<QuietClient>(() => new QuietClient(), LazyThreadSafetyMode.PublicationOnly);

        private static readonly ConcurrentQueue<Answer> Answers = new ConcurrentQueue<Answer>();

        /// <summary>Returns at once. The answer can be taken in a later frame.</summary>
        public static void Ask(int number) => _ = Task.Run(() => Fetch(number));

        public static bool TryTake(out Answer answer) => Answers.TryDequeue(out answer);

        // Not on the main thread, so nothing of the game or of Unity may be used here.
        private static async Task Fetch(int number)
        {
            try
            {
                var bytes = await Http.Value.Get(Route).WaitAsync(LongestWait).ConfigureAwait(false);
                var payload = NeedsPayload.FromJson(Encoding.UTF8.GetString(bytes));
                Answers.Enqueue(payload.Ready
                    ? new Answer(number, payload, null)
                    : new Answer(number, null, "it has no needs to send"));
            }
            catch (Exception e)
            {
                Answers.Enqueue(new Answer(number, null, e.Message));
            }
        }
    }
}
