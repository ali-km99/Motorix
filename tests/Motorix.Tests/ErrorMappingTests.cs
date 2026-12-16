using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;

namespace Motorix.Tests;

public class ErrorMappingTests
{
    [Fact]
    public void AppException_MapsOwnCodeAndStatus()
    {
        var (error, status) = ErrorMapper.Map(new NotFoundException("missing"));
        Assert.Equal(ErrorCodes.NotFound, error.Code);
        Assert.Equal(404, status);
    }

    [Fact]
    public void ValidationException_CarriesDetails()
    {
        var details = new Dictionary<string, string[]> { ["name"] = new[] { "required" } };
        var (error, status) = ErrorMapper.Map(new AppValidationException("bad", details));
        Assert.Equal(ErrorCodes.ValidationError, error.Code);
        Assert.Equal(400, status);
        Assert.NotNull(error.Details);
    }

    [Fact]
    public void UnknownException_MapsInternal500()
    {
        var (error, status) = ErrorMapper.Map(new InvalidOperationException("boom"));
        Assert.Equal(ErrorCodes.Internal, error.Code);
        Assert.Equal(500, status);
    }

    [Fact]
    public void Conflict_UsesConflictCode()
    {
        var (error, status) = ErrorMapper.Map(new ConflictException("dup", ErrorCodes.IdempotencyConflict));
        Assert.Equal(ErrorCodes.IdempotencyConflict, error.Code);
        Assert.Equal(409, status);
    }

    [Fact]
    public void BadHttpRequest_MapsValidation400_NotInternal()
    {
        var (error, status) = ErrorMapper.Map(new BadHttpRequestException("malformed", 400));
        Assert.Equal(ErrorCodes.ValidationError, error.Code);
        Assert.Equal(400, status);
    }

    [Fact]
    public void JsonException_MapsValidation400_NotInternal()
    {
        var (error, status) = ErrorMapper.Map(new JsonException("bad json"));
        Assert.Equal(ErrorCodes.ValidationError, error.Code);
        Assert.Equal(400, status);
    }
}
