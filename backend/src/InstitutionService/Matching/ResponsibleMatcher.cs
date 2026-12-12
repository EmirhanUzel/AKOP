using InstitutionService.Models;

namespace InstitutionService.Matching;

// "Kurum şablonu" eşleşmesi: kurumun ili ihbarın iliyle aynı, ilçesi aynı ya da boş (il geneli, ör. büyükşehir)
// ve kategoriyi kapsayan bir birimi var. Birden çok kurum çıkabilir (ilçe belediyesi ve büyükşehir)
public static class ResponsibleMatcher
{
    // departments: Organization'ı yüklenmiş birimler. Kurum başına tek birim döner (ilk eklenen)
    public static List<Department> Match(
        IEnumerable<Department> departments,
        string categoryCode,
        string city,
        string? district)
    {
        var normalizedCity = PlaceName.Normalize(city);
        var normalizedDistrict = PlaceName.Normalize(district);

        return departments
            .Where(department => department.CategoryCodes.Contains(categoryCode))
            .Where(department => PlaceName.Normalize(department.Organization.City) == normalizedCity)
            .Where(department =>
                department.Organization.District == null ||
                PlaceName.Normalize(department.Organization.District) == normalizedDistrict)
            .GroupBy(department => department.OrganizationId)
            .Select(group => group.OrderBy(department => department.CreatedAt).First())
            // İlçe kurumu önce: tek ana sorumlu seçilecekse en yerel kurum
            .OrderBy(department => department.Organization.District == null)
            .ThenBy(department => department.Organization.Name)
            .ToList();
    }
}
