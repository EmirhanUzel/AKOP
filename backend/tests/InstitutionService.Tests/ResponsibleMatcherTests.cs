using InstitutionService.Matching;
using InstitutionService.Models;

namespace InstitutionService.Tests;

public class ResponsibleMatcherTests
{
    private static readonly Organization Cankaya = new() { Name = "Çankaya Belediyesi", City = "Ankara", District = "Çankaya" };
    private static readonly Organization Kecioren = new() { Name = "Keçiören Belediyesi", City = "Ankara", District = "Keçiören" };
    private static readonly Organization Buyuksehir = new() { Name = "Ankara Büyükşehir Belediyesi", City = "Ankara" };
    private static readonly Organization Aski = new() { Name = "ASKİ", City = "Ankara" };
    private static readonly Organization Izmir = new() { Name = "İzmir Büyükşehir Belediyesi", City = "İzmir" };

    private static Department Dept(Organization organization, string name, params string[] codes)
    {
        return new Department
        {
            OrganizationId = organization.Id,
            Organization = organization,
            Name = name,
            CategoryCodes = codes.ToList()
        };
    }

    private static readonly List<Department> Departments = new()
    {
        Dept(Cankaya, "Fen İşleri", "ROAD_DAMAGE", "SIDEWALK"),
        Dept(Cankaya, "Temizlik İşleri", "WASTE"),
        Dept(Kecioren, "Fen İşleri", "ROAD_DAMAGE"),
        Dept(Buyuksehir, "Yol Bakım", "ROAD_DAMAGE"),
        Dept(Aski, "Şebeke", "WATER_LEAK"),
        Dept(Izmir, "Yol Bakım", "ROAD_DAMAGE")
    };

    private static List<string> Names(string category, string city, string? district)
    {
        return ResponsibleMatcher.Match(Departments, category, city, district)
            .Select(department => $"{department.Organization.Name} / {department.Name}")
            .ToList();
    }

    [Fact]
    public void DistrictAndCityWideOrganizations_BothMatch_DistrictFirst()
    {
        Assert.Equal(
            new[] { "Çankaya Belediyesi / Fen İşleri", "Ankara Büyükşehir Belediyesi / Yol Bakım" },
            Names("ROAD_DAMAGE", "Ankara", "Çankaya"));
    }

    [Fact]
    public void OtherDistrict_DoesNotMatch()
    {
        Assert.DoesNotContain("Keçiören Belediyesi / Fen İşleri", Names("ROAD_DAMAGE", "Ankara", "Çankaya"));
    }

    [Fact]
    public void OtherCity_DoesNotMatch()
    {
        Assert.Equal(new[] { "İzmir Büyükşehir Belediyesi / Yol Bakım" }, Names("ROAD_DAMAGE", "İzmir", "Konak"));
    }

    [Fact]
    public void CategoryPicksDepartment()
    {
        Assert.Equal(new[] { "Çankaya Belediyesi / Temizlik İşleri" }, Names("WASTE", "Ankara", "Çankaya"));
        Assert.Equal(new[] { "ASKİ / Şebeke" }, Names("WATER_LEAK", "Ankara", "Çankaya"));
    }

    [Fact]
    public void NoDepartmentForCategory_ReturnsEmpty()
    {
        Assert.Empty(Names("LIGHTING", "Ankara", "Çankaya"));
    }

    [Fact]
    public void MissingDistrict_OnlyCityWideOrganizations()
    {
        Assert.Equal(new[] { "Ankara Büyükşehir Belediyesi / Yol Bakım" }, Names("ROAD_DAMAGE", "Ankara", null));
    }

    [Theory]
    [InlineData("ankara", "çankaya")]
    [InlineData("ANKARA", "CANKAYA")]
    [InlineData(" Ankara ", "Cankaya")]
    public void CaseAndTurkishCharacters_AreIgnored(string city, string district)
    {
        Assert.Contains("Çankaya Belediyesi / Fen İşleri", Names("ROAD_DAMAGE", city, district));
    }

    [Theory]
    [InlineData("İzmir", "IZMIR")]
    [InlineData("izmir", "IZMIR")]
    [InlineData("Keçiören", "KECIOREN")]
    [InlineData("Şişli", "SISLI")]
    [InlineData(null, "")]
    public void PlaceName_Normalize(string? value, string expected)
    {
        Assert.Equal(expected, PlaceName.Normalize(value));
    }
}
