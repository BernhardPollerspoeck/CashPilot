using CashPilot.Domain.Enums;

namespace CashPilot.Application.DTOs;

public record CategoryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public CategoryType Type { get; init; }
    public string? Icon { get; init; }
    public string? Color { get; init; }
    public bool IsDefault { get; init; }
    public int SortOrder { get; init; }
}

public record CreateCategoryDto
{
    public required string Name { get; init; }
    public CategoryType Type { get; init; }
    public string? Icon { get; init; }
    public string? Color { get; init; }
}

public record UpdateCategoryDto
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public string? Color { get; init; }
    public int SortOrder { get; init; }
}
