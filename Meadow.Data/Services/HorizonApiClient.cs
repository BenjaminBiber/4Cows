using System.Net;
using System.Text.Json;
using Meadow.Shared.Models.Horizon;

namespace Meadow.Data.Services;

/// <summary>Wo Meadow.Horizon laeuft (Horizon__BaseUrl) und mit welchem Schluessel (Horizon__ApiKey).</summary>
public sealed record HorizonApiOptions(string? BaseUrl, string? ApiKey);

/// <summary>
/// Holt den Bestand vom Programm Meadow.Horizon auf dem Horizon-PC
/// (https://github.com/BenjaminBiber/Meadow.Horizon). Dessen API kann viel mehr; Meadow
/// braucht nur die Tiere.
/// </summary>
public sealed class HorizonApiClient(HttpClient http, HorizonApiOptions options) : IHorizonSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<HorizonSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.BaseUrl) || string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new HorizonSourceException(
                "Horizon ist nicht eingerichtet: Horizon__BaseUrl und Horizon__ApiKey müssen gesetzt sein.");
        }

        if (!Uri.TryCreate(options.BaseUrl.Trim().TrimEnd('/') + "/api/v1/animals", UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https"))
        {
            throw new HorizonSourceException($"Horizon__BaseUrl ist keine gültige Adresse: {options.BaseUrl}");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("X-Api-Key", options.ApiKey.Trim());
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new HorizonSourceException(await DescribeAsync(response, cancellationToken));
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var page = await JsonSerializer.DeserializeAsync<AnimalPage>(body, Json, cancellationToken);
            return ToSnapshot(page);
        }
        catch (HttpRequestException ex)
        {
            throw new HorizonSourceException(
                $"Meadow.Horizon ist unter {options.BaseUrl} nicht erreichbar. Läuft das Programm auf dem Horizon-PC, " +
                "und ist es im lokalen Netz freigegeben?", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HorizonSourceException("Meadow.Horizon hat nicht rechtzeitig geantwortet.", ex);
        }
        catch (JsonException ex)
        {
            throw new HorizonSourceException($"Unter {options.BaseUrl} antwortet etwas anderes als Meadow.Horizon.", ex);
        }
    }

    private static HorizonSnapshot ToSnapshot(AnimalPage? page)
    {
        // Ein Teil des Bestands waere schlimmer als keiner: was fehlt, sieht aus wie nie dagewesen.
        if (page?.Items is null || page.HasMore)
        {
            throw new HorizonSourceException("Meadow.Horizon hat keinen vollständigen Bestand geliefert.");
        }

        return new HorizonSnapshot
        {
            Animals = page.Items.Select(a => new HorizonAnimal
            {
                AnimalId = a.AnimalId > 0 ? a.AnimalId.ToString(System.Globalization.CultureInfo.InvariantCulture) : "",
                // Kein Halsband ist in Meadow die 0.
                CollarNumber = a.CollarNumber is > 0 and <= int.MaxValue ? (int)a.CollarNumber.Value : 0,
                EarTag = Text(a.EarTag),
                IsGone = a.IsGone,
                Location = Text(a.Location),
                Group = Text(a.Group),
                Description = Text(a.Description),
            }).ToList(),
        };
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static async Task<string> DescribeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return "Meadow.Horizon hat den Schlüssel abgelehnt. Stimmt Horizon__ApiKey noch?";
        }

        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var problem = await JsonSerializer.DeserializeAsync<Problem>(body, Json, cancellationToken);
            if (!string.IsNullOrWhiteSpace(problem?.Detail))
            {
                return problem.Detail;
            }
        }
        catch (JsonException)
        {
            // Dann eben nur der Statuscode.
        }

        return $"Meadow.Horizon antwortet mit HTTP {(int)response.StatusCode}.";
    }

    // isGone ist Pflicht: fehlte das Feld nach einer Umbenennung, gaelte sonst jedes abgegangene Tier als aktiv.
    private sealed record AnimalPage(List<Animal>? Items, bool HasMore);

    private sealed class Animal
    {
        public required int AnimalId { get; init; }
        public long? CollarNumber { get; init; }
        public string? EarTag { get; init; }
        public required bool IsGone { get; init; }
        public string? Location { get; init; }
        public string? Group { get; init; }
        public string? Description { get; init; }
    }

    private sealed record Problem(string? Detail);
}
