using Microsoft.AspNetCore.Mvc;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;


namespace YourProjectNamespace.Controllers
{
    public class ServiceController : Controller
    {
        // Configurations - Update these with your actual credentials
        private const string EpicorBaseUrl = "https://your-epicor-server/api/v2/";
        private const string EpicorUsername = "your_username";
        private const string EpicorPassword = "your_password";
        private const string EpicorCompany = "your_company_id";

        private const string MevisioBaseUrl = "https://your-mevisio-instance.com";
        private const string MevisioApiKey = "your_mevisio_api_key";

        /// <summary>
        /// Action 1: Pulls data from Epicor and immediately pushes it to Mevisio.
        /// You can trigger this by visiting: https://localhost:xxxx/Service/SyncEpicorToMevisio?baqName=YourBaqName
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SyncEpicorToMevisio(string baqName)
        {
            if (string.IsNullOrEmpty(baqName))
            {
                return BadRequest("Missing required parameter: baqName");
            }

            using (var client = new HttpClient())
            {
                try
                {
                    // 1. Setup Epicor Request
                    client.BaseAddress = new Uri(EpicorBaseUrl);
                    var authBytes = Encoding.ASCII.GetBytes($"{EpicorUsername}:{EpicorPassword}");
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

                    // 2. Fetch raw data from Epicor BAQ
                    string epicorEndpoint = $"odata/{EpicorCompany}/BaqSvc/{baqName}/Data";
                    HttpResponseMessage epicorResponse = await client.GetClientResponseAsync(epicorEndpoint);

                    if (!epicorResponse.IsSuccessStatusCode)
                    {
                        return StatusCode((int)epicorResponse.StatusCode, $"Epicor error: {epicorResponse.ReasonPhrase}");
                    }

                    string rawEpicorJson = await epicorResponse.Content.ReadAsStringAsync();

                    // 3. Clear headers to switch to Mevisio context
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {MevisioApiKey}");

                    // 4. Push the raw Epicor JSON straight to Mevisio
                    var content = new StringContent(rawEpicorJson, Encoding.UTF8, "application/json");
                    HttpResponseMessage mevisioResponse = await client.PostAsync(MevisioBaseUrl, content);

                    if (!mevisioResponse.IsSuccessStatusCode)
                    {
                        return StatusCode((int)mevisioResponse.StatusCode, $"Mevisio error: {mevisioResponse.ReasonPhrase}");
                    }

                    // Success view or response
                    ViewBag.Message = $"Successfully synced BAQ '{baqName}' to Mevisio.";
                    return View(); // Assumes you have a SyncEpicorToMevisio.cshtml view, or change to: return Content("Success");
                }
                catch (Exception ex)
                {
                    return StatusCode(500, $"Internal server error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Action 2: Endpoint that accepts ANY incoming JSON data from Epicor Webhooks/BPMs 
        /// and forwards it straight to Mevisio without needing C# Model classes.
        /// Route: POST https://localhost:xxxx/Service/ReceiveAndForward
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ReceiveAndForward([FromBody] JsonNode rawData)
        {
            if (rawData == null)
            {
                return BadRequest("No JSON data received in request body.");
            }

            using (var client = new HttpClient())
            {
                try
                {
                    // Convert untyped JSON payload directly to a string
                    string jsonString = rawData.ToString();

                    // Setup Mevisio Request
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {MevisioApiKey}");
                    var content = new StringContent(jsonString, Encoding.UTF8, "application/json");

                    // Post to Mevisio
                    HttpResponseMessage response = await client.PostAsync(MevisioBaseUrl, content);

                    if (response.IsSuccessStatusCode)
                    {
                        return Json(new { success = true, message = "Data forwarded to Mevisio successfully." });
                    }

                    return StatusCode((int)response.StatusCode, $"Mevisio rejected data: {response.ReasonPhrase}");
                }
                catch (Exception ex)
                {
                    return StatusCode(500, $"Internal server error: {ex.Message}");
                }
            }
        }
    }

    /// <summary>
    /// Helper extension to keep the HttpClient calls clean inside the controller.
    /// </summary>
    public static class HttpClientExtensions
    {
        public static Task<HttpResponseMessage> GetClientResponseAsync(this HttpClient client, string url)
        {
            return client.GetAsync(url);
        }
    }
}

