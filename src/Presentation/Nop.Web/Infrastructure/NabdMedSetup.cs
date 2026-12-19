using System.Globalization;
using System.Text.Json;
using Nop.Core.Domain;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Topics;
using Nop.Data;
using Nop.Services.Catalog;
using Nop.Services.Configuration;
using Nop.Services.Discounts;
using Nop.Services.Localization;
using Nop.Services.Media;
using Nop.Services.Seo;
using Nop.Services.Stores;
using Nop.Services.Topics;

namespace Nop.Web.Infrastructure;

internal static class NabdMedSetup
{
    private static readonly (string Slug, string Name, string Description, string Image, int ExpectedRows)[] Departments =
    [
        ("vital-signs", "الأجهزة التشخيصية", "أجهزة قياس الضغط والسكر والحرارة ونسبة الأكسجين.", "monitoring.webp", 15),
        ("respiratory-care", "العناية التنفسية", "أجهزة رذاذ، وأطقم غسيل الأنف، وملحقات للرعاية التنفسية.", "respiratory.webp", 15),
        ("mobility-support", "الحركة وإعادة التأهيل", "كراسٍ متحركة ومشايات وعكازات وعصيّ للمساعدة على الحركة.", "mobility.webp", 15),
        ("first-aid", "الإسعافات والعناية بالجروح", "حقائب إسعاف وضمادات وشاش وأشرطة طبية.", "first-aid.webp", 9),
        ("medical-consumables", "المستهلكات الطبية", "قفازات نيتريل وكمامات للاستخدام اليومي.", "catalog-13.jpg", 6)
    ];

    public static async Task ApplyAsync(WebApplication app)
    {
        if (!DataSettingsManager.IsDatabaseInstalled())
            throw new InvalidOperationException("Install the nopCommerce database before applying the Madar Med catalog.");

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var categories = services.GetRequiredService<ICategoryService>();
        var products = services.GetRequiredService<IProductService>();
        var pictures = services.GetRequiredService<IPictureService>();
        var urls = services.GetRequiredService<IUrlRecordService>();
        var settings = services.GetRequiredService<ISettingService>();
        var stores = services.GetRequiredService<IStoreService>();
        var discounts = services.GetRequiredService<IDiscountService>();
        var topics = services.GetRequiredService<ITopicService>();
        var languages = services.GetRequiredService<ILanguageService>();
        var localized = services.GetRequiredService<ILocalizedEntityService>();
        var enabledLanguages = await languages.GetAllLanguagesAsync();
        var english = enabledLanguages.First(language =>
            language.LanguageCulture.StartsWith("en", StringComparison.OrdinalIgnoreCase));
        foreach (var language in enabledLanguages)
        {
            var displayOrder = language.Id == english.Id ? 0 : Math.Max(1, language.DisplayOrder);
            if (language.DisplayOrder == displayOrder)
                continue;
            language.DisplayOrder = displayOrder;
            await languages.UpdateLanguageAsync(language);
        }
        var root = app.Environment.ContentRootPath;
        var assets = Path.Combine(root, "Themes", "NabdMed", "Content", "images");
        var rows = (await File.ReadAllLinesAsync(Path.Combine(root, "App_Data", "NabdMed", "catalog.psv")))
            .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split('|')).ToArray();

        if (rows.Length != 60 || rows.Any(row => row.Length != 7) ||
            Departments.Any(department => rows.Count(row => row[0] == department.Slug) != department.ExpectedRows))
            throw new InvalidOperationException("The catalog does not match the expected product rows for each medical department.");

        var allCategories = await categories.GetAllCategoriesAsync(showHidden: true);
        var englishDepartments = new[]
        {
            ("Monitoring devices", "Blood pressure monitors, glucose meters, thermometers and pulse oximeters."),
            ("Respiratory care", "Nebulisers, nasal rinse kits and respiratory care accessories."),
            ("Mobility and support", "Wheelchairs, rollators, crutches and walking canes."),
            ("First aid and wound care", "First aid kits, bandages, gauze and medical tape."),
            ("Medical consumables", "Nitrile gloves and disposable face masks in a range of sizes and styles.")
        };
        var departmentIds = new Dictionary<string, int>();
        var now = DateTime.UtcNow;
        for (var index = 0; index < Departments.Length; index++)
        {
            var department = Departments[index];
            var category = allCategories.FirstOrDefault(item => item.Name == department.Name && item.ParentCategoryId == 0);
            if (category is null && department.Slug == "first-aid")
                category = allCategories.FirstOrDefault(item => item.Name == "الإسعافات والمستهلكات" && item.ParentCategoryId == 0);

            if (category is null)
            {
                var picture = await pictures.InsertPictureAsync(await File.ReadAllBytesAsync(Path.Combine(assets, department.Image)),
                    Path.GetExtension(department.Image) == ".jpg" ? "image/jpeg" : "image/webp", department.Slug, department.Name);
                category = new Category
                {
                    Name = department.Name,
                    Description = $"<p>{department.Description}</p>",
                    PictureId = picture.Id,
                    CategoryTemplateId = 1,
                    PageSize = 15,
                    AllowCustomersToSelectPageSize = true,
                    PageSizeOptions = "15,30",
                    ShowOnHomepage = true,
                    Published = true,
                    DisplayOrder = index,
                    CreatedOnUtc = now,
                    UpdatedOnUtc = now
                };
                await categories.InsertCategoryAsync(category);
            }

            if (category.Name != department.Name)
            {
                category.Name = department.Name;
                category.Description = $"<p>{department.Description}</p>";
                await categories.UpdateCategoryAsync(category);
            }

            await urls.SaveSlugAsync(category, department.Slug, 0);
            departmentIds.Add(department.Slug, category.Id);
            var (englishName, englishDescription) = englishDepartments[index];
            await localized.SaveLocalizedValueAsync(category, item => item.Name, englishName, english.Id);
            await localized.SaveLocalizedValueAsync(category, item => item.Description, $"<p>{englishDescription}</p>", english.Id);
        }

        var pictureIds = new Dictionary<string, int>();
        var featured = new HashSet<int> { 0, 15, 30, 45 };
        for (var index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            var price = decimal.Parse(row[2], CultureInfo.InvariantCulture);
            var sku = $"NABD-{index + 1:000}";
            if (sku is "NABD-020" or "NABD-021" or "NABD-022" or "NABD-027" or "NABD-029")
                continue;
            var imageIndex = int.Parse(row[4], CultureInfo.InvariantCulture);
            var description = $"{row[3]}. صورة توضيحية لفئة المنتج.";
            var product = await EnsureProductAsync(products, categories, pictures, urls, assets, pictureIds, sku,
                row[1], description, price, departmentIds[row[0]], $"catalog-{imageIndex:00}.jpg",
                featured.Contains(index), false, now);
            if (row[0] == "medical-consumables")
            {
                var mappings = await categories.GetProductCategoriesByProductIdAsync(product.Id, showHidden: true);
                foreach (var previous in mappings.Where(mapping => mapping.CategoryId == departmentIds["first-aid"]))
                    await categories.DeleteProductCategoryAsync(previous);
            }
            var englishDescription = $"{row[6]}. Representative product image.";
            await localized.SaveLocalizedValueAsync(product, item => item.Name, row[5], english.Id);
            await localized.SaveLocalizedValueAsync(product, item => item.ShortDescription, englishDescription, english.Id);
            await localized.SaveLocalizedValueAsync(product, item => item.FullDescription,
                $"<p>{System.Net.WebUtility.HtmlEncode(englishDescription)}</p>", english.Id);
        }

        foreach (var amount in new[] { 25, 50, 100 })
        {
            var product = await EnsureProductAsync(products, categories, pictures, urls, assets, pictureIds,
                $"NABD-GIFT-{amount}", $"بطاقة هدية مدار ميد بقيمة {amount} دينار",
                "بطاقة هدية رقمية. أدخل اسم المستلم وبريده عند إضافتها للسلة. يُستخدم رمز البطاقة للدفع في المتجر بعد تفعيلها.",
                amount, null, "madar-gift-product.jpg", false, true, now);
            if (product.Name.Contains("نبض ميد", StringComparison.Ordinal))
            {
                product.Name = product.Name.Replace("نبض ميد", "مدار ميد", StringComparison.Ordinal);
                await products.UpdateProductAsync(product);
            }
            var giftPictures = await pictures.GetPicturesByProductIdAsync(product.Id);
            foreach (var giftPicture in giftPictures.Where(image => image.SeoFilename == "gift-card"))
                await pictures.UpdatePictureAsync(giftPicture.Id,
                    await File.ReadAllBytesAsync(Path.Combine(assets, "madar-gift-product.jpg")),
                    "image/jpeg", "madar-gift-product");
            const string description = "Digital gift card. Enter the recipient’s name and email when adding it to the cart. The activated code can be redeemed at checkout.";
            await localized.SaveLocalizedValueAsync(product, item => item.Name, $"Madar Med gift card · {amount} JOD", english.Id);
            await localized.SaveLocalizedValueAsync(product, item => item.ShortDescription, description, english.Id);
            await localized.SaveLocalizedValueAsync(product, item => item.FullDescription, $"<p>{description}</p>", english.Id);
        }

        using var sample = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "App_Data", "Installation", "SampleData.json")));
        var demoProducts = sample.RootElement.GetProperty("Products").GetProperty("Products").EnumerateArray()
            .Select(item => item.GetProperty("Name").GetString()).ToHashSet(StringComparer.Ordinal);
        var demoCategories = sample.RootElement.GetProperty("Categories").EnumerateArray()
            .Select(item => item.GetProperty("Name").GetString()).ToHashSet(StringComparer.Ordinal);
        foreach (var product in await products.SearchProductsAsync())
        {
            if (!demoProducts.Contains(product.Name))
                continue;
            product.Published = false;
            await products.UpdateProductAsync(product);
        }
        foreach (var category in allCategories.Where(item => item.ParentCategoryId == 0 && demoCategories.Contains(item.Name)))
        {
            category.Published = false;
            await categories.UpdateCategoryAsync(category);
        }

        await EnsureTopicAsync(topics, urls, "NabdMedAbout", "about-nabd-med", "عن مدار ميد",
            "<p>مدار ميد متجر للأجهزة الطبية والمستلزمات المنزلية، يضم أجهزة قياس ومستلزمات التنفس والحركة والإسعافات.</p><p>استخدم تفاصيل المنتج للمقارنة، أو اسأل مساعد التسوّق عن التوفر والسعر. للاستفسار عن الطلب، <a href='/contactus'>تواصل معنا</a>.</p>");
        await EnsureTopicAsync(topics, urls, "NabdMedShipping", "nabd-shipping", "الشحن والإرجاع",
            "<p>يعرض المتجر خيارات الشحن والتكلفة أثناء إتمام الطلب بعد إدخال العنوان.</p><p>لطلب الإرجاع أو الاستفسار عن الشحنة، <a href='/contactus'>تواصل معنا</a> مع رقم طلبك وحالة العبوة.</p>");
        await EnsureTopicAsync(topics, urls, "NabdMedGifts", "nabd-gifts", "بطاقات الهدايا وقسائم الخصم",
            "<p>اختر قيمة بطاقة الهدية الرقمية، ثم أضف بيانات المستلم في صفحة المنتج. بعد تفعيل البطاقة، يستخدم المستلم رمزها في السلة.</p><ul><li><a href='/nabd-gift-25'>بطاقة بقيمة ٢٥ دينارًا</a></li><li><a href='/nabd-gift-50'>بطاقة بقيمة ٥٠ دينارًا</a></li><li><a href='/nabd-gift-100'>بطاقة بقيمة ١٠٠ دينار</a></li></ul><p>لقسيمة الخصم، أدخل <strong>NABD10</strong> في السلة للحصول على خصم ١٠٪.</p>");

        foreach (var (systemName, title, body) in new[]
        {
            ("NabdMedAbout", "About Madar Med", "<p>Madar Med brings together devices and supplies for home care, from health monitoring and respiratory equipment to mobility aids and first aid.</p><p>Compare product details, ask the shopping assistant about prices, or <a href='/contactus'>contact us</a> about an order.</p>"),
            ("NabdMedShipping", "Shipping and returns", "<p>Available shipping options and their cost appear at checkout after you enter your delivery address.</p><p>For returns or delivery questions, <a href='/contactus'>contact us</a> with your order number and the condition of the package.</p>"),
            ("NabdMedGifts", "Gift cards and vouchers", "<p>Choose a digital gift card and add the recipient’s details on the product page. The recipient can redeem the code at checkout once the card is activated.</p><ul><li><a href='/nabd-gift-25'>25 JOD gift card</a></li><li><a href='/nabd-gift-50'>50 JOD gift card</a></li><li><a href='/nabd-gift-100'>100 JOD gift card</a></li></ul><p>Use <strong>NABD10</strong> for 10% off or <strong>NABD5</strong> for 5 JOD off eligible orders.</p>")
        })
        {
            var topic = await topics.GetTopicBySystemNameAsync(systemName);
            await localized.SaveLocalizedValueAsync(topic, item => item.Title, title, english.Id);
            await localized.SaveLocalizedValueAsync(topic, item => item.Body, body, english.Id);
        }

        foreach (var (code, percentage, amount) in new[] { ("NABD10", true, 10m), ("NABD5", false, 5m) })
        {
            if ((await discounts.GetAllDiscountsAsync(couponCode: code, showHidden: true, isActive: null)).Count != 0)
                continue;
            await discounts.InsertDiscountAsync(new Discount
            {
                Name = $"Madar Med {code}",
                DiscountType = DiscountType.AssignedToOrderSubTotal,
                UsePercentage = percentage,
                DiscountPercentage = percentage ? amount : 0,
                DiscountAmount = percentage ? 0 : amount,
                RequiresCouponCode = true,
                CouponCode = code,
                IsActive = true
            });
        }

        var store = (await stores.GetAllStoresAsync()).First();
        store.Name = "مدار ميد | Madar Med";
        store.CompanyName = "مدار ميد";
        store.DefaultTitle = "مدار ميد | Madar Med";
        store.DefaultMetaDescription = "متجر مدار ميد للأجهزة الطبية ومستلزمات الرعاية المنزلية.";
        store.DefaultLanguageId = english.Id;
        await stores.UpdateStoreAsync(store);
        await localized.SaveLocalizedValueAsync(store, item => item.Name, "Madar Med", english.Id);
        await localized.SaveLocalizedValueAsync(store, item => item.DefaultTitle, "Madar Med", english.Id);
        await localized.SaveLocalizedValueAsync(store, item => item.DefaultMetaDescription,
            "Shop medical equipment and supplies for everyday home care at Madar Med.", english.Id);

        var localization = await settings.LoadSettingAsync<LocalizationSettings>();
        localization.AutomaticallyDetectLanguage = false;
        await settings.SaveSettingAsync(localization);

        var storefront = await settings.LoadSettingAsync<StoreInformationSettings>();
        storefront.DefaultStoreTheme = "NabdMed";
        storefront.AllowCustomerToSelectTheme = false;
        await settings.SaveSettingAsync(storefront);

        app.Logger.LogInformation("Madar Med catalog provisioned with {Products} products across {Departments} departments, plus three gift cards.", rows.Length - 5, departmentIds.Count);
    }

    private static async Task<Product> EnsureProductAsync(IProductService products, ICategoryService categories,
        IPictureService pictures, IUrlRecordService urls, string assets, Dictionary<string, int> pictureIds,
        string sku, string name, string description, decimal price, int? categoryId, string image,
        bool featured, bool gift, DateTime now)
    {
        var product = await products.GetProductBySkuAsync(sku);
        if (product is null)
        {
            product = new Product
            {
                Sku = sku,
                Name = name,
                ShortDescription = description,
                FullDescription = $"<p>{System.Net.WebUtility.HtmlEncode(description)}</p>",
                ProductType = ProductType.SimpleProduct,
                ProductTemplateId = 1,
                Price = price,
                IsGiftCard = gift,
                GiftCardType = GiftCardType.Virtual,
                IsShipEnabled = !gift,
                IsTaxExempt = gift,
                VisibleIndividually = true,
                Published = true,
                ShowOnHomepage = featured,
                OrderMinimumQuantity = 1,
                OrderMaximumQuantity = 20,
                CreatedOnUtc = now,
                UpdatedOnUtc = now
            };
            await products.InsertProductAsync(product);
        }

        await urls.SaveSlugAsync(product, sku.ToLowerInvariant(), 0);
        if (categoryId is int id && !(await categories.GetProductCategoriesByProductIdAsync(product.Id, showHidden: true)).Any(item => item.CategoryId == id))
            await categories.InsertProductCategoryAsync(new ProductCategory { ProductId = product.Id, CategoryId = id });

        if ((await products.GetProductPicturesByProductIdAsync(product.Id)).Count > 0)
            return product;
        if (!pictureIds.TryGetValue(image, out var pictureId))
        {
            var picture = await pictures.InsertPictureAsync(await File.ReadAllBytesAsync(Path.Combine(assets, image)),
                "image/jpeg", Path.GetFileNameWithoutExtension(image));
            pictureId = picture.Id;
            pictureIds.Add(image, pictureId);
        }
        await products.InsertProductPictureAsync(new ProductPicture { ProductId = product.Id, PictureId = pictureId });
        return product;
    }

    private static async Task EnsureTopicAsync(ITopicService topics, IUrlRecordService urls,
        string systemName, string slug, string title, string body)
    {
        var topic = await topics.GetTopicBySystemNameAsync(systemName);
        if (topic is null)
        {
            topic = new Topic { SystemName = systemName, Title = title, Body = body, Published = true, IncludeInSitemap = true, TopicTemplateId = 1 };
            await topics.InsertTopicAsync(topic);
        }
        if (systemName == "NabdMedAbout" && topic.Title == "عن نبض ميد")
        {
            topic.Title = title;
            topic.Body = body;
            await topics.UpdateTopicAsync(topic);
        }
        await urls.SaveSlugAsync(topic, slug, 0);
    }

}
