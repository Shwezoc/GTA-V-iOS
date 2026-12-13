using System;
using System.Collections.Generic;

namespace SHWEZOV.RP.Core;

public sealed class RPState
{
    public int SchemaVersion { get; set; } = 1;
    public CharacterData Character { get; set; } = new();
    public EconomyData Economy { get; set; } = new();
    public WorkData Work { get; set; } = new();
    public LifeData Life { get; set; } = new();
    public HousingData Housing { get; set; } = new();
    public CrimeData Crime { get; set; } = new();
    public SocialData Social { get; set; } = new();
    public TransportData Transport { get; set; } = new();
    public List<RPTransaction> Transactions { get; set; } = new();
    public List<RPMessage> Messages { get; set; } = new();
    public List<string> Notifications { get; set; } = new();
    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSimulationUtc { get; set; } = DateTime.UtcNow;
}
public sealed class CharacterData
{
    public string FirstName { get; set; } = "New";
    public string LastName { get; set; } = "Citizen";
    public string DateOfBirth { get; set; } = "2000-01-01";
    public string StateId { get; set; } = "SA-000001";
    public string PhoneNumber { get; set; } = "555-0100";
    public string Hometown { get; set; } = "Los Santos, San Andreas";
    public string ModelName { get; set; } = "player_zero";
    public bool CharacterCreated { get; set; }
    public bool HasClassCLicense { get; set; }
    public int CivilReputation { get; set; }
    public int PoliceReputation { get; set; }
    public int CriminalReputation { get; set; }
}
public sealed class EconomyData
{
    public decimal Bank { get; set; } = 500m;
    public decimal Cash { get; set; } = 1000m;
    public decimal DirtyCash { get; set; }
    public decimal Debt { get; set; }
    public decimal CreditScore { get; set; } = 650m;
}
public sealed class WorkData
{
    public string CurrentJob { get; set; } = "Unemployed";
    public decimal HourlyWage { get; set; }
    public bool OnShift { get; set; }
    public DateTime ShiftStartedUtc { get; set; }
    public DateTime LastPaidUtc { get; set; }
    public decimal WageRemainder { get; set; }
    public int ExperienceMinutes { get; set; }
    public int EmployerReputation { get; set; }
}
public sealed class LifeData
{
    public int Hunger { get; set; } = 100;
    public int Thirst { get; set; } = 100;
    public int Energy { get; set; } = 100;
    public int Health { get; set; } = 100;
    public int Hygiene { get; set; } = 100;
    public int Stress { get; set; }
    public DateTime LastNeedsTickUtc { get; set; } = DateTime.UtcNow;
}
public sealed class HousingData
{
    public string Address { get; set; } = "Paleto Bay";
    public string Status { get; set; } = "Rented";
    public decimal MonthlyRent { get; set; } = 450m;
    public decimal RentArrears { get; set; }
    public string LastRentMonth { get; set; } = DateTime.UtcNow.ToString("yyyy-MM");
    public int StorageSlots { get; set; } = 20;
    public bool BasicFurnished { get; set; } = true;
}
public sealed class CrimeData
{
    public int Heat { get; set; }
    public bool CarThiefCareerUnlocked { get; set; }
    public int CarThiefReputation { get; set; }
    public int ArrestCount { get; set; }
    public int JailMinutesRemaining { get; set; }
    public int OutstandingFines { get; set; }
    public string CriminalRecord { get; set; } = "Clear";
}
public sealed class SocialData
{
    public List<RPContact> Contacts { get; set; } = new();
    public int RelationshipReputation { get; set; }
}
public sealed class RPContact
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public int Trust { get; set; }
    public int Affinity { get; set; }
    public DateTime LastContactUtc { get; set; } = DateTime.UtcNow;
    public bool Muted { get; set; }
}
public sealed class TransportData
{
    public List<string> OwnedVehicles { get; set; } = new();
    public string SelectedDestination { get; set; } = "Paleto Bay";
    public string LastVehicleModel { get; set; } = "";
    public float LastVehicleX { get; set; }
    public float LastVehicleY { get; set; }
    public float LastVehicleZ { get; set; }
    public float LastVehicleHeading { get; set; }
    public bool HasRegisteredVehicle { get; set; }
}
public sealed class RPTransaction
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Type { get; set; } = "";
    public decimal Amount { get; set; }
    public string Account { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
public sealed class RPMessage
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public bool Read { get; set; }
}