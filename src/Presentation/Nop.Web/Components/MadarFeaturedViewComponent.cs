using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Domain.Catalog;
using Nop.Services.Catalog;
using Nop.Services.Security;
using Nop.Services.Seo;
using Nop.Services.Stores;
using Nop.Web.Factories;
using Nop.Web.Models.Catalog;

namespace Nop.Web.Components;

public sealed class MadarFeaturedViewComponent(
    IProductService productService,
    ICategoryService categoryService,
    IProductModelFactory productModelFactory,
    IUrlRecordService urlRecords,
    IStoreContext storeContext,
    IAclService aclService,
    IStoreMappingService storeMappingService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string department)
    {
        const int filteredCardCount = 4;
        var selected = MadarDepartment.All.FirstOrDefault(d => d.Slug == department);
        var store = await storeContext.GetCurrentStoreAsync();
        var products = new List<Product>();
        var usedProductIds = new HashSet<int>();
        var featured = new List<(Product Product, HashSet<int> CategoryIds)>();
        if (selected is null)
        {
            foreach (var product in await productService.GetAllProductsDisplayedOnHomepageAsync())
            {
                if (!product.VisibleIndividually || !productService.ProductIsAvailable(product) ||
                    !await aclService.AuthorizeAsync(product) || !await storeMappingService.AuthorizeAsync(product))
                    continue;

                var categories = await categoryService.GetProductCategoriesByProductIdAsync(product.Id);
                featured.Add((product, categories.Select(mapping => mapping.CategoryId).ToHashSet()));
            }
        }

        IEnumerable<MadarDepartment> departments = selected is null ? MadarDepartment.All : [selected];
        foreach (var item in departments)
        {
            if (await urlRecords.GetBySlugAsync(item.Slug) is not { IsActive: true, EntityName: "Category" } record)
                continue;

            var category = await categoryService.GetCategoryByIdAsync(record.EntityId);
            if (category is not { Published: true, Deleted: false } ||
                !await aclService.AuthorizeAsync(category) || !await storeMappingService.AuthorizeAsync(category))
                continue;

            if (selected is not null)
            {
                products.AddRange(await productService.SearchProductsAsync(pageSize: filteredCardCount,
                    categoryIds: [category.Id], storeId: store.Id, visibleIndividuallyOnly: true));
                break;
            }

            var representative = featured.FirstOrDefault(entry =>
                entry.CategoryIds.Contains(category.Id) && !usedProductIds.Contains(entry.Product.Id)).Product;
            if (representative is null)
            {
                var candidates = await productService.SearchProductsAsync(pageSize: usedProductIds.Count + 1,
                    categoryIds: [category.Id], storeId: store.Id, visibleIndividuallyOnly: true);
                representative = candidates.FirstOrDefault(product => !usedProductIds.Contains(product.Id));
            }

            if (representative is not null)
            {
                products.Add(representative);
                usedProductIds.Add(representative.Id);
            }
        }

        var model = (await productModelFactory.PrepareProductOverviewModelsAsync(products)).ToList();
        return View("~/Themes/NabdMed/Views/Shared/Components/MadarFeatured/Default.cshtml", model);
    }
}
