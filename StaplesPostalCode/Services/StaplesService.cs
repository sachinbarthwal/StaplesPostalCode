using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using StaplesPostalCode.Models;

namespace StaplesPostalCode.Services;

/// <summary>
/// Service to fetch nearby Staples stores from their public API
/// Handles caching and deduplication of store entries
/// </summary>
public class StaplesService : IStaplesService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<StaplesService> _logger;
    private readonly IConfiguration _configuration;

    // Canadian postal code validation pattern (e.g., M5G2C2)
    private static readonly Regex PostalCodeRegex = new(@"^[A-Z]\d[A-Z]\d[A-Z]\d$", RegexOptions.Compiled);

    public StaplesService(IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<StaplesService> logger, IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Get nearby Staples stores for a Canadian postal code
    /// CancellationToken allows graceful cancellation if client disconnects or request times out
    /// </summary>
    public async Task<IEnumerable<StoreDto>> GetNearbyStoresAsync(string postalCode, CancellationToken cancellationToken = default)
    {
        // Step 1: Validate postal code format (requirement: accept Canadian postal code)
        if (string.IsNullOrWhiteSpace(postalCode))
            throw new ArgumentException("Postal code is required");

        // Normalize: remove spaces and convert to uppercase (M5G 2C2 -> M5G2C2)
        var normalized = postalCode.Replace(" ", "").ToUpperInvariant();
        if (!PostalCodeRegex.IsMatch(normalized))
            throw new ArgumentException("Invalid postal code format. Expected format: A1A1A1");

        // Step 2: Check in-memory cache (Bonus: improves performance by avoiding repeated API calls)
        if (_cache.TryGetValue(normalized, out IEnumerable<StoreDto> cached))
        {
            _logger.LogInformation("Cache hit for {PostalCode}", normalized);
            return cached;
        }

        _logger.LogInformation("Fetching stores for {PostalCode}", normalized);

        // Step 3: Call Staples external API (requirement: use https://api.stores.staples.ca/api/locations)
        var apiUrl = $"{_configuration["StaplesApi:BaseUrl"]}{normalized}";
        var client = _httpClientFactory.CreateClient("StaplesApi");
        var response = await client.GetStringAsync(apiUrl, cancellationToken); // CancellationToken propagated to HTTP call

        // Step 4: Parse response and handle duplicates
        // The API returns multiple entries for same physical store (e.g., CA-25, CA-CP-25, CA-W-25)
        // We merge these into a single store entry to avoid showing duplicates
        var stores = DeduplicateStores(response);

        // Step 5: Return up to 5 stores (requirement: return 5 stores close to postal code)
        var result = stores.Values.OrderBy(s => s.StoreNumber).Take(5).ToList();
        
        _logger.LogInformation("Returning {Count} stores", result.Count);

        // Step 6: Cache results for 1 hour (Bonus: in-memory cache)
        _cache.Set(normalized, result, TimeSpan.FromHours(1));
        return result;
    }

    /// <summary>
    /// Parse API response and merge duplicate store entries
    /// Problem: API returns CA-25, CA-CP-25, CA-W-25 for the same store #25
    /// Solution: Extract store number and merge all entries with same number
    /// </summary>
    private Dictionary<string, StoreDto> DeduplicateStores(string json)
    {
        var stores = new Dictionary<string, StoreDto>();

        using var doc = JsonDocument.Parse(json);
        foreach (var location in doc.RootElement.EnumerateArray())
        {
            // Extract store number (e.g., "25" from "CA-CP-25")
            var storeNum = ExtractStoreNumber(location);
            if (string.IsNullOrEmpty(storeNum)) continue;

            if (!stores.ContainsKey(storeNum))
            {
                // First time seeing this store - create new entry with all required fields
                // Requirement: Store Number, Full Address, Phone, Specialities, Primary Hours
                stores[storeNum] = BuildStoreFromLocation(location, storeNum);
            }
            else
            {
                // Already have this store - merge additional data (e.g., specialties from copy center)
                MergeAdditionalData(stores[storeNum], location);
            }
        }

        return stores;
    }

    /// <summary>
    /// Extract store number from API location entry
    /// Try profile.location_store_number first, fallback to extracting digits from fid
    /// </summary>
    private string ExtractStoreNumber(JsonElement location)
    {
        // Method 1: Check profile.location_store_number (most reliable)
        if (location.TryGetProperty("profile", out var profile) && 
            profile.TryGetProperty("location_store_number", out var num))
        {
            var storeNum = num.GetString();
            if (!string.IsNullOrWhiteSpace(storeNum)) 
                return storeNum;
        }

        // Method 2: Extract trailing digits from fid (e.g., "CA-CP-25" -> "25")
        if (location.TryGetProperty("fid", out var fid))
        {
            var match = Regex.Match(fid.GetString() ?? "", @"(\d+)$");
            if (match.Success) 
                return match.Value;
        }

        return string.Empty;
    }

    /// <summary>
    /// Build a new store DTO from location data
    /// Requirement: Returns Store Number, Full Address, Phone, Specialities, Primary Hours
    /// </summary>
    private StoreDto BuildStoreFromLocation(JsonElement location, string storeNumber)
    {
        return new StoreDto
        {
            StoreNumber = storeNumber,
            FullAddress = BuildAddress(location),
            PhoneNumber = GetPropertyValue(location, "local_phone"),
            Specialities = ExtractSpecialties(location),
            PrimaryHours = ExtractHours(location)
        };
    }

    /// <summary>
    /// Merge additional data from duplicate location entry
    /// Only unions specialties and fills missing phone/hours
    /// </summary>
    private void MergeAdditionalData(StoreDto store, JsonElement location)
    {
        // Union specialties (store might have both "Store" and "Print Shop")
        var newSpecialties = ExtractSpecialties(location);
        if (newSpecialties?.Any() == true)
        {
            store.Specialities = store.Specialities?.Union(newSpecialties) ?? newSpecialties;
        }

        // Fill missing phone or hours if this entry has them
        store.PhoneNumber ??= GetPropertyValue(location, "local_phone");
        store.PrimaryHours ??= ExtractHours(location);
    }

    /// <summary>
    /// Build full address from location parts (address_1, city, region, postal code)
    /// Requirement: Full Address
    /// </summary>
    private string BuildAddress(JsonElement location)
    {
        var addressParts = new[] {
            GetPropertyValue(location, "address_1"),
            GetPropertyValue(location, "address_2"),
            GetPropertyValue(location, "city"),
            GetPropertyValue(location, "region"),
            GetPropertyValue(location, "post_code")
        };

        // Join non-empty parts with comma separator
        return string.Join(", ", addressParts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    /// <summary>
    /// Extract specialties from location (e.g., ["Staples", "Store", "Print Shop"])
    /// Requirement: Specialities
    /// </summary>
    private List<string>? ExtractSpecialties(JsonElement location)
    {
        if (location.TryGetProperty("specialties", out var specialties) && 
            specialties.ValueKind == JsonValueKind.Object)
        {
            return specialties.EnumerateObject().Select(x => x.Name).ToList();
        }
        return null;
    }

    /// <summary>
    /// Extract primary hours from location
    /// Requirement: Primary Hours
    /// Deserialize to object to preserve structure after JsonDocument disposal
    /// </summary>
    private object? ExtractHours(JsonElement location)
    {
        if (location.TryGetProperty("hours:primary", out var hours))
        {
            return JsonSerializer.Deserialize<object>(hours.GetRawText());
        }
        return null;
    }

    /// <summary>
    /// Safe helper to get string property value from JsonElement
    /// </summary>
    private string? GetPropertyValue(JsonElement location, string propertyName)
    {
        return location.TryGetProperty(propertyName, out var value) ? value.GetString() : null;
    }
}
