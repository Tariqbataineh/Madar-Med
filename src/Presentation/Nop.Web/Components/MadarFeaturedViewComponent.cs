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
        var selected = MadarDepartment.All.FirstOrDefault(d => d.Slug == department);
        IEnumerable<Product> products = [];
        if (selected is null)
        {
            products = await (await productService.GetAllProductsDisplayedOnHomepageAsync())
                .Where(p => p.VisibleIndividually && productService.ProductIsAvailable(p))
                .WhereAwait(async p => await aclService.AuthorizeAsync(p) && await storeMappingService.AuthorizeAsync(p))
                .Take(4).ToListAsync();
        }
        else if (await urlRecords.GetBySlugAsync(selected.Slug) is { IsActive: true, EntityName: "Category" } record)
        {
            var category = await categoryService.GetCategoryByIdAsync(record.EntityId);
            if (category is { Published: true, Deleted: false } && await aclService.AuthorizeAsync(category) && await storeMappingService.AuthorizeAsync(category))
            {
                var store = await storeContext.GetCurrentStoreAsync();
                products = await productService.SearchProductsAsync(pageSize: 4, categoryIds: [category.Id], storeId: store.Id, visibleIndividuallyOnly: true);
            }
        }
        var model = (await productModelFactory.PrepareProductOverviewModelsAsync(products)).ToList();
        return View("~/Themes/NabdMed/Views/Shared/Components/MadarFeatured/Default.cshtml", model);
    }
}
