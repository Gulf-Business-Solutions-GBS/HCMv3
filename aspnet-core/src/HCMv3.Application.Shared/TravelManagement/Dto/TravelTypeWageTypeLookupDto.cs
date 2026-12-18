namespace HCMv3.TravelManagement.Dto;

/// <summary>A wage type that a travel type may pay its per diem on.</summary>
public class TravelTypeWageTypeLookupDto
{
    public int Id { get; set; }

    public string Code { get; set; }

    public string NameEn { get; set; }

    public string NameAr { get; set; }
}
