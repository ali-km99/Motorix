using Motorix.BuildingBlocks.Api;
using Motorix.Modules.Dealer.Dtos;

namespace Motorix.Modules.Dealer.Cars;

/// <summary>دورة إعلان السيارة الكاملة + الصور + الميزات (المرحلة 3).</summary>
public interface ICarService
{
    Task<CarDto> CreateAsync(CreateCarRequest request, CancellationToken cancellationToken = default);

    Task<CarDto> UpdateAsync(long carId, UpdateCarRequest request, CancellationToken cancellationToken = default);

    Task<CarDto> GetAsync(long carId, CancellationToken cancellationToken = default);

    Task<PagedResult<CarDto>> ListAsync(int page, int pageSize, string? search, int? listingStatus, CancellationToken cancellationToken = default);

    Task<CarDto> ChangeStatusAsync(long carId, StatusChangeRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(long carId, CancellationToken cancellationToken = default);

    Task<CarImageDto> AddImageAsync(long carId, AddImageRequest request, CancellationToken cancellationToken = default);

    Task SetPrimaryImageAsync(long carId, long imageId, CancellationToken cancellationToken = default);

    Task RemoveImageAsync(long carId, long imageId, CancellationToken cancellationToken = default);

    Task<FeatureDto> CreateFeatureAsync(CreateFeatureRequest request, CancellationToken cancellationToken = default);

    Task<FeatureDto> UpdateFeatureAsync(long featureId, CreateFeatureRequest request, CancellationToken cancellationToken = default);

    Task DeleteFeatureAsync(long featureId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FeatureDto>> ListFeaturesAsync(CancellationToken cancellationToken = default);

    Task AssignFeatureAsync(long carId, long featureId, CancellationToken cancellationToken = default);

    Task UnassignFeatureAsync(long carId, long featureId, CancellationToken cancellationToken = default);
}
