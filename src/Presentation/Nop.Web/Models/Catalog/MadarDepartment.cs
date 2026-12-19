namespace Nop.Web.Models.Catalog;

public sealed record MadarDepartment(string Slug, string English, string Arabic, string Image)
{
    public static IReadOnlyList<MadarDepartment> All { get; } =
    [
        new("vital-signs", "Monitoring", "الأجهزة التشخيصية", "monitoring.webp"),
        new("respiratory-care", "Respiratory care", "العناية التنفسية", "respiratory.webp"),
        new("mobility-support", "Mobility", "الحركة وإعادة التأهيل", "mobility.webp"),
        new("first-aid", "First aid", "الإسعافات والمستهلكات", "first-aid.webp")
    ];

    public string Title(bool arabic) => arabic ? Arabic : English;
}
