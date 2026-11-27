var builder = WebApplication.CreateBuilder(args);

// Servicio complementario de integración contable – escucha internamente en 5050
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5050);
});

var app = builder.Build();

// Métricas de sesión
string ultimaComunicacion = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
int totalErrores = 0;

// Lista en memoria de registros contables (cada transacción genera 2 líneas: DB y CR)
var asientos = new List<AsientoContable>
{
    new AsientoContable
    {
        Id = 1,
        TransaccionId = 1,
        IdTipoInventario = 3,
        Descripcion = "Entrada inicial de insumos: Papel Bond A4 Resma",
        CuentaContable = "1110-03",
        TipoMovimientoContable = "DB",
        Fecha = DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd HH:mm:ss"),
        Monto = 550.00m,
        Estado = "Contabilizado"
    },
    new AsientoContable
    {
        Id = 2,
        TransaccionId = 1,
        IdTipoInventario = 3,
        Descripcion = "Entrada inicial de insumos: Papel Bond A4 Resma",
        CuentaContable = "2110-01",
        TipoMovimientoContable = "CR",
        Fecha = DateTime.Now.AddDays(-30).ToString("yyyy-MM-dd HH:mm:ss"),
        Monto = 550.00m,
        Estado = "Contabilizado"
    }
};

// IDs de transacciones ya procesadas para prevención de duplicados
var transaccionesRegistradas = new HashSet<int> { 1 };

// GET / – Estado del servicio
app.MapGet("/", () => Results.Ok(new
{
    servicio = "Servicio de Integración Contable – C# / ASP.NET Core",
    tecnologia = "C# / ASP.NET Core (.NET 11)",
    estado = "Activo",
    puerto = 5050,
    totalContabilizados = transaccionesRegistradas.Count,
    totalAsientos = asientos.Count,
    totalErrores = totalErrores,
    ultimaComunicacion = ultimaComunicacion
}));

// GET /api/contabilidad/asientos – Lista todos los registros contables
app.MapGet("/api/contabilidad/asientos", () =>
{
    ultimaComunicacion = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    return Results.Ok(asientos);
});

// POST /api/contabilidad/asientos – Recibe movimiento y genera dos líneas DB + CR
app.MapPost("/api/contabilidad/asientos", (AsientoRequest request) =>
{
    ultimaComunicacion = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    if (request.Monto <= 0)
    {
        totalErrores++;
        return Results.BadRequest(new { exito = false, mensaje = "El importe debe ser mayor a cero." });
    }
    if (string.IsNullOrWhiteSpace(request.CuentaDebito) || string.IsNullOrWhiteSpace(request.CuentaCredito))
    {
        totalErrores++;
        return Results.BadRequest(new { exito = false, mensaje = "Las cuentas de débito y crédito son obligatorias." });
    }

    // Prevención de duplicados
    if (request.TransaccionId.HasValue && transaccionesRegistradas.Contains(request.TransaccionId.Value))
    {
        var existentes = asientos.Where(a => a.TransaccionId == request.TransaccionId.Value).ToList();
        return Results.Ok(new
        {
            exito = true,
            duplicado = true,
            mensaje = $"La transacción #{request.TransaccionId.Value} ya fue procesada contablemente.",
            asientos = existentes
        });
    }

    string fecha = string.IsNullOrWhiteSpace(request.Fecha)
        ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        : request.Fecha;

    string descripcion = request.Descripcion ?? "Operación de inventario";
    int tipoInvId = request.IdTipoInventario ?? 0;

    // Línea DB (Débito)
    var lineaDB = new AsientoContable
    {
        Id = asientos.Count + 1,
        TransaccionId = request.TransaccionId ?? 0,
        IdTipoInventario = tipoInvId,
        Descripcion = descripcion,
        CuentaContable = request.CuentaDebito,
        TipoMovimientoContable = "DB",
        Fecha = fecha,
        Monto = request.Monto,
        Estado = "Contabilizado"
    };
    asientos.Add(lineaDB);

    // Línea CR (Crédito)
    var lineaCR = new AsientoContable
    {
        Id = asientos.Count + 1,
        TransaccionId = request.TransaccionId ?? 0,
        IdTipoInventario = tipoInvId,
        Descripcion = descripcion,
        CuentaContable = request.CuentaCredito,
        TipoMovimientoContable = "CR",
        Fecha = fecha,
        Monto = request.Monto,
        Estado = "Contabilizado"
    };
    asientos.Add(lineaCR);

    if (request.TransaccionId.HasValue && request.TransaccionId.Value > 0)
        transaccionesRegistradas.Add(request.TransaccionId.Value);

    return Results.Created("/api/contabilidad/asientos", new
    {
        exito = true,
        duplicado = false,
        mensaje = "Impacto contable registrado. Se generaron dos líneas (DB y CR).",
        asientos = new List<AsientoContable> { lineaDB, lineaCR }
    });
});

app.Run();

// Modelos
public class AsientoContable
{
    public int Id { get; set; }
    public int TransaccionId { get; set; }
    public int IdTipoInventario { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public string CuentaContable { get; set; } = string.Empty;
    public string TipoMovimientoContable { get; set; } = "DB"; // "DB" o "CR"
    public string Fecha { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string Estado { get; set; } = "Contabilizado";
}

public class AsientoRequest
{
    public int? TransaccionId { get; set; }
    public int? IdTipoInventario { get; set; }
    public string? TipoMovimiento { get; set; }
    public string? Fecha { get; set; }
    public string? Descripcion { get; set; }
    public string? CuentaDebito { get; set; }
    public string? CuentaCredito { get; set; }
    public decimal Monto { get; set; }
}
