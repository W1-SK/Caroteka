namespace Caroteka.Domain.Characters;

public sealed class InventoryData
{
    public List<InventoryItem> Items { get; set; } = [];

    public CurrencyAmount Currency { get; set; } = new();

    public decimal CarryingCapacityMultiplier { get; set; } = 1.0m;

    public decimal GetCarryingCapacity(int strengthScore) =>
        strengthScore * 15m * (CarryingCapacityMultiplier <= 0m ? 1.0m : CarryingCapacityMultiplier);

    public decimal GetTotalCarriedWeight() =>
        Items.Sum(item => item.Weight * item.Quantity);
}

public sealed class InventoryItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string Name { get; set; } = string.Empty;

    public int Quantity { get; set; } = 1;

    public decimal Weight { get; set; }

    public decimal Value { get; set; }

    public bool IsEquipped { get; set; }

    public bool IsAttuned { get; set; }

    public string Description { get; set; } = string.Empty;

    public Guid? CompendiumItemId { get; set; }
}

public sealed class CurrencyAmount
{
    public int PlatinumPieces { get; set; }

    public int GoldPieces { get; set; }

    public int ElectrumPieces { get; set; }

    public int SilverPieces { get; set; }

    public int CopperPieces { get; set; }
}
