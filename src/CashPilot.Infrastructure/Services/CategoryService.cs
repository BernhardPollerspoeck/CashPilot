using CashPilot.Application.DTOs;
using CashPilot.Application.Interfaces;
using CashPilot.Domain.Entities;
using CashPilot.Domain.Enums;
using CashPilot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CashPilot.Infrastructure.Services;

public class CategoryService : ICategoryService
{
    private readonly IUserDbContextFactory _dbContextFactory;
    private readonly ICurrentUserService _currentUserService;

    private static readonly Dictionary<string, (CategoryType Type, string Color, string Icon)> DefaultCategories = new()
    {
        // Income Categories
        ["Salary"] = (CategoryType.Income, "#4CAF50", "💰"),
        ["Bonus"] = (CategoryType.Income, "#8BC34A", "🎁"),
        ["Freelance"] = (CategoryType.Income, "#CDDC39", "💼"),
        ["Interest"] = (CategoryType.Income, "#FFC107", "📈"),
        ["Other Income"] = (CategoryType.Income, "#FF9800", "💵"),

        // Expense Categories
        ["Housing"] = (CategoryType.Expense, "#F44336", "🏠"),
        ["Groceries"] = (CategoryType.Expense, "#E91E63", "🛒"),
        ["Transport"] = (CategoryType.Expense, "#9C27B0", "🚗"),
        ["Insurance"] = (CategoryType.Expense, "#673AB7", "🛡️"),
        ["Leisure"] = (CategoryType.Expense, "#3F51B5", "🎮"),
        ["Health"] = (CategoryType.Expense, "#2196F3", "🏥"),
        ["Education"] = (CategoryType.Expense, "#03A9F4", "📚"),
        ["Taxes"] = (CategoryType.Expense, "#00BCD4", "📋"),
        ["Business"] = (CategoryType.Expense, "#009688", "🏢"),
        ["Other Expense"] = (CategoryType.Expense, "#607D8B", "📦")
    };

    public CategoryService(IUserDbContextFactory dbContextFactory, ICurrentUserService currentUserService)
    {
        _dbContextFactory = dbContextFactory;
        _currentUserService = currentUserService;
    }

    private UserDbContext GetContext()
    {
        if (!_currentUserService.UserId.HasValue)
            throw new InvalidOperationException("User not authenticated");
        return (UserDbContext)_dbContextFactory.CreateDbContext(_currentUserService.UserId.Value);
    }

    public async Task<List<CategoryDto>> GetAllAsync(CategoryType? type = null, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var query = context.Categories.AsQueryable();

        if (type.HasValue)
            query = query.Where(c => c.Type == type.Value);

        var categories = await query
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        return categories.Select(MapToDto).ToList();
    }

    public async Task<CategoryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var category = await context.Categories.FindAsync([id], cancellationToken);
        return category == null ? null : MapToDto(category);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var maxSortOrder = await context.Categories
            .Where(c => c.Type == dto.Type)
            .MaxAsync(c => (int?)c.SortOrder, cancellationToken) ?? 0;

        var category = new Category
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = dto.Name,
            Type = dto.Type,
            Icon = dto.Icon,
            Color = dto.Color,
            IsDefault = false,
            SortOrder = maxSortOrder + 1
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(UpdateCategoryDto dto, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var category = await context.Categories.FindAsync([dto.Id], cancellationToken)
            ?? throw new InvalidOperationException("Category not found");

        category.Name = dto.Name;
        category.Icon = dto.Icon;
        category.Color = dto.Color;
        category.SortOrder = dto.SortOrder;

        await context.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var category = await context.Categories.FindAsync([id], cancellationToken);
        if (category != null)
        {
            context.Categories.Remove(category);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task CreateDefaultCategoriesAsync(IEnumerable<string> selectedCategories, CancellationToken cancellationToken = default)
    {
        var context = GetContext();
        var userId = _currentUserService.UserId!.Value;

        var sortOrderIncome = 0;
        var sortOrderExpense = 0;

        foreach (var categoryName in selectedCategories)
        {
            if (!DefaultCategories.TryGetValue(categoryName, out var config))
                continue;

            var sortOrder = config.Type == CategoryType.Income ? ++sortOrderIncome : ++sortOrderExpense;

            var category = new Category
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = categoryName,
                Type = config.Type,
                Color = config.Color,
                Icon = config.Icon,
                IsDefault = true,
                SortOrder = sortOrder
            };

            context.Categories.Add(category);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public static IEnumerable<string> GetDefaultCategoryNames() => DefaultCategories.Keys;

    private static CategoryDto MapToDto(Category c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        Type = c.Type,
        Icon = c.Icon,
        Color = c.Color,
        IsDefault = c.IsDefault,
        SortOrder = c.SortOrder
    };
}
