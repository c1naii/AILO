using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private readonly HttpClient suggestionsClient = new HttpClient(new HttpClientHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { Timeout = TimeSpan.FromSeconds(7), MaxResponseContentBufferSize = 32768 };
        private CancellationTokenSource suggestionRequest;

        private void CancelSuggestions()
        {
            if (suggestionRequest != null) suggestionRequest.Cancel();
        }

        private async void FetchSuggestions(Command cmd)
        {
            var query = (cmd.url ?? "").Trim();
            string endpoint;
            if (cmd.provider == "google") endpoint = "https://suggestqueries.google.com/complete/search?client=firefox&hl=ru&q=";
            else if (cmd.provider == "duck") endpoint = "https://duckduckgo.com/ac/?type=list&q=";
            else return;
            if (query.Length < 2 || query.Length > 100 || query.IndexOfAny(new[] {'.',':','@','/','\\','?','#'}) >= 0) return;

            CancelSuggestions();
            var request = new CancellationTokenSource();
            suggestionRequest = request;
            try
            {
                using (var response = await suggestionsClient.GetAsync(endpoint + Uri.EscapeDataString(query), request.Token))
                {
#if SMOKE
                    if (Environment.GetEnvironmentVariable("AILO_VERIFY_SUGGEST") == "1")
                        Console.WriteLine("Suggestion provider " + cmd.provider + ": " + (int)response.StatusCode);
#endif
                    if (!response.IsSuccessStatusCode || request.IsCancellationRequested || IsDisposed) return;
                    var parsed = json.DeserializeObject(await response.Content.ReadAsStringAsync()) as IList;
                    var values = parsed != null && parsed.Count > 1 ? parsed[1] as IList : null;
                    if (values == null || request.IsCancellationRequested || IsDisposed) return;
                    var items = values.OfType<string>().Where(value => value.Length <= 100).Take(10).ToArray();
                    shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { suggestionId = cmd.id, items }));
                }
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            finally
            {
                if (suggestionRequest == request) suggestionRequest = null;
                request.Dispose();
            }
        }
    }
}
