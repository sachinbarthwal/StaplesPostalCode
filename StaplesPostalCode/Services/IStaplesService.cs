using StaplesPostalCode.Models;

namespace StaplesPostalCode.Services;

/// <summary>
/// Service interface for Staples store operations
/// </summary>
public interface IStaplesService
{
    /// <summary>
    /// Get nearby Staples stores for a given postal code
    /// </summary>
    /// <param name="postalCode">Canadian postal code</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of up to 5 nearby stores</returns>
    Task<IEnumerable<StoreDto>> GetNearbyStoresAsync(string postalCode, CancellationToken cancellationToken = default);
}
