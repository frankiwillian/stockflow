using static StockFlow.Application.Demo.DemoProductStory;

namespace StockFlow.Application.Demo;

/// <summary>What happens to a product during the demonstration.</summary>
internal enum DemoProductStory
{
    /// <summary>Sells and is bought again when it reaches the reorder point.</summary>
    Sells,

    /// <summary>Sells, but the last purchase is late, so it runs out.</summary>
    SupplierIsLate,

    /// <summary>Sells until it runs out, because the buyer refuses to buy it again.</summary>
    Discontinued,

    /// <summary>In stock and never sells.</summary>
    Idle,

    /// <summary>Just added, with the demand typed by the buyer. The first purchase has arrived.</summary>
    New,

    /// <summary>Just added and never bought.</summary>
    NewWithoutStock,
}

/// <param name="Sku">SKU.</param>
/// <param name="Name">Name.</param>
/// <param name="UnitCost">Unit cost.</param>
/// <param name="LeadTimeDays">Days until the supplier delivers.</param>
/// <param name="PackMultiple">Units in a pack.</param>
/// <param name="Popularity">Chance of being in an order, compared with the other products.</param>
/// <param name="UsualQuantity">Units in an order, more or less.</param>
/// <param name="ServiceLevel">Service level, as a percentage.</param>
/// <param name="Story">What happens to it.</param>
/// <param name="ManualDemand">Daily demand typed by the buyer, only for new products.</param>
internal sealed record DemoProduct(
    string Sku,
    string Name,
    decimal UnitCost,
    int LeadTimeDays,
    int PackMultiple,
    int Popularity,
    int UsualQuantity,
    decimal ServiceLevel = 95m,
    DemoProductStory Story = Sells,
    decimal? ManualDemand = null);

/// <summary>The products of a made-up hardware distributor.</summary>
internal static class DemoCatalog
{
    public static readonly IReadOnlyList<DemoProduct> Products =
    [
        new("FER-001", "Furadeira de impacto 650 W", 189.90m, 5, 1, 10, 8, 97.5m),
        new("FER-002", "Parafusadeira a bateria 12 V", 264.50m, 5, 1, 9, 8, 97.5m),
        new("FER-003", "Esmerilhadeira angular 4 1/2\" 850 W", 219.00m, 5, 1, 8, 7, 97.5m),
        new("FER-004", "Serra mármore 1300 W", 298.00m, 7, 1, 6, 4, Story: SupplierIsLate),
        new("FER-005", "Serra tico-tico 500 W", 174.90m, 15, 1, 3, 2),
        new("FER-006", "Lixadeira orbital 200 W", 159.90m, 15, 1, 3, 2),
        new("FER-007", "Martelete rompedor SDS Plus 800 W", 489.00m, 7, 1, 5, 4),
        new("FER-008", "Soprador térmico 1500 W", 129.90m, 18, 1, 2, 2, 90m),
        new("MAN-001", "Martelo unha 25 mm", 24.90m, 7, 6, 8, 6),
        new("MAN-002", "Alicate universal 8\"", 27.50m, 7, 6, 8, 6),
        new("MAN-003", "Alicate de corte diagonal 6\"", 23.80m, 7, 6, 5, 5),
        new("MAN-004", "Jogo de chaves combinadas 6 a 22 mm", 98.00m, 10, 1, 5, 3),
        new("MAN-005", "Chave de fenda 1/4\" x 6\"", 8.90m, 7, 12, 7, 12),
        new("MAN-006", "Chave Phillips 1/4\" x 6\"", 9.20m, 7, 12, 8, 12),
        new("MAN-007", "Trena 5 m com trava", 14.50m, 7, 12, 9, 10, Story: SupplierIsLate),
        new("MAN-008", "Nível de alumínio 40 cm", 32.00m, 10, 6, 4, 4),
        new("MAN-009", "Serrote 22\"", 38.50m, 10, 6, 3, 4),
        new("MAN-010", "Chave inglesa 10\"", 42.90m, 10, 6, 4, 4),
        new("MAN-011", "Arco de serra fixo 12\"", 19.90m, 10, 6, 6, 8, 90m, Discontinued),
        new("FIX-001", "Parafuso sextavado M8 x 50 mm", 0.62m, 7, 100, 10, 200),
        new("FIX-002", "Parafuso chipboard 4,0 x 40 mm", 0.11m, 7, 500, 10, 500),
        new("FIX-003", "Parafuso chipboard 5,0 x 60 mm", 0.19m, 7, 500, 8, 400),
        new("FIX-004", "Porca sextavada M8", 0.18m, 7, 100, 8, 200),
        new("FIX-005", "Arruela lisa M8", 0.09m, 7, 100, 7, 200),
        new("FIX-006", "Bucha de nylon 8 mm", 0.12m, 7, 200, 10, 400),
        new("FIX-007", "Bucha de nylon 10 mm", 0.21m, 7, 200, 7, 200),
        new("FIX-008", "Prego 17 x 27 (kg)", 15.80m, 5, 20, 8, 15),
        new("FIX-009", "Rebite de alumínio 4,0 x 12 mm", 0.08m, 10, 500, 5, 300, 90m),
        new("ABR-001", "Disco de corte inox 4 1/2\"", 4.20m, 7, 25, 10, 50),
        new("ABR-002", "Disco flap 4 1/2\" grão 60", 9.80m, 7, 10, 7, 20),
        new("ABR-003", "Disco diamantado turbo 110 mm", 21.50m, 10, 5, 7, 10),
        new("ABR-004", "Lixa d'água grão 220", 1.60m, 7, 50, 7, 50),
        new("ABR-005", "Broca de aço rápido 6 mm", 6.40m, 7, 10, 7, 15),
        new("ABR-006", "Broca de vídea 8 mm", 5.90m, 7, 10, 8, 15),
        new("ELE-001", "Fita isolante 19 mm x 20 m", 5.80m, 5, 10, 10, 30),
        new("ELE-002", "Cabo flexível 2,5 mm² (rolo 100 m)", 189.00m, 4, 1, 10, 12, 99m),
        new("ELE-003", "Disjuntor monopolar 20 A", 11.90m, 7, 12, 7, 12),
        new("ELE-004", "Tomada 2P+T 10 A com placa", 9.40m, 7, 10, 8, 20),
        new("ELE-005", "Lâmpada LED 9 W bivolt", 5.20m, 7, 10, 9, 40, Story: SupplierIsLate),
        new("HID-001", "Veda rosca 18 mm x 25 m", 3.90m, 5, 20, 9, 30),
        new("HID-002", "Torneira de jardim 1/2\"", 22.40m, 10, 6, 5, 6),
        new("HID-003", "Adesivo para PVC 175 g", 14.90m, 7, 12, 6, 10),
        new("PAR-001", "Cortador de piso manual 90 cm", 412.00m, 25, 1, 0, 0, 90m, Idle),
        new("PAR-002", "Morsa de bancada nº 5", 268.00m, 25, 1, 0, 0, 90m, Idle),
        new("PAR-003", "Talha manual de corrente 1 t", 598.00m, 30, 1, 0, 0, 90m, Idle),
        new("PAR-004", "Escada extensível de fibra 6 m", 879.00m, 30, 1, 0, 0, 90m, Idle),
        new("PAR-005", "Carrinho plataforma 300 kg", 449.00m, 25, 1, 0, 0, 90m, Idle),
        new("NOV-001", "Trena a laser 40 m", 149.00m, 15, 1, 0, 0, Story: New, ManualDemand: 2),
        new("NOV-002", "Lanterna de cabeça LED recarregável", 39.90m, 10, 10, 0, 0, Story: New, ManualDemand: 4),
        new("NOV-003", "Furadeira sem fio 20 V brushless", 549.00m, 20, 1, 0, 0, Story: NewWithoutStock, ManualDemand: 1),
    ];

    public static readonly IReadOnlyList<string> Customers =
    [
        "Construtora Horizonte", "Casa do Construtor Ltda.", "Serralheria Dois Irmãos", "Marcenaria Ipê", "Elétrica São Jorge",
        "Depósito Boa Vista", "Oficina do Beto", "Reformas Alvorada", "Condomínio Jardim das Flores", "Metalúrgica Santa Rita",
        "Materiais Pedra Branca", "Hidráulica Central",
    ];
}
