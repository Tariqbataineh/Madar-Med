namespace Nop.Web.Models.Catalog;

public sealed record MadarDepartment(string Slug, string English, string Arabic, string Image)
{
    public static IReadOnlyList<MadarDepartment> All { get; } =
    [
        new("vital-signs", "Monitoring", "الأجهزة التشخيصية", "monitoring.webp"),
        new("respiratory-care", "Respiratory care", "العناية التنفسية", "respiratory.webp"),
        new("mobility-support", "Mobility", "الحركة وإعادة التأهيل", "mobility.webp"),
        new("first-aid", "First aid", "الإسعافات والجروح", "first-aid.webp"),
        new("medical-consumables", "Medical consumables", "المستهلكات الطبية", "catalog-13.jpg")
    ];

    public string Title(bool arabic) => arabic ? Arabic : English;
}
