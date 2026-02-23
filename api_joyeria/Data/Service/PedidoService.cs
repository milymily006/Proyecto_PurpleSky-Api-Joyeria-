using api_joyeria.Data.IRepository;
using api_joyeria.Data.IService;
using api_joyeria.DTOs.Requests;
using api_joyeria.DTOs.Responses;
using api_joyeria.DTOs.Responses;
using api_joyeria.Models;
using AutoMapper;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace api_joyeria.Data.Service
{
    public class PedidoService : IPedidoService
    {
        private readonly IPedidoRepository _pedidoRepo;
        private readonly IProductoRepository _productoRepo;
        private readonly IClienteRepository _clienteRepo;
        private readonly IMapper _mapper;
        private readonly JoyeriaDbContext _context;

        public PedidoService(IPedidoRepository pedidoRepo, IProductoRepository productoRepo, IClienteRepository clienteRepo, IMapper mapper, JoyeriaDbContext context)
        {
            _pedidoRepo = pedidoRepo;
            _productoRepo = productoRepo;
            _clienteRepo = clienteRepo;
            _mapper = mapper;
            _context = context;
        }

        public async Task<PedidoResponse> CreateAsync(PedidoRequest request)
        {
            if (request.ProductosIds.Count != request.Cantidades.Count)
                throw new Exception("El número de productos no coincide con el número de cantidades.");

            var cliente = await _clienteRepo.GetByIdAsync(request.ClienteId);
            if (cliente == null)
                throw new Exception($"Cliente con ID {request.ClienteId} no encontrado.");

            decimal total = 0;
            var detalles = new List<DetallePedido>();

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    for (int i = 0; i < request.ProductosIds.Count; i++)
                    {
                        var producto = await _productoRepo.GetByIdAsync(request.ProductosIds[i]);
                        if (producto == null)
                            throw new Exception($"Producto con ID {request.ProductosIds[i]} no encontrado.");

                        if (producto.Stock < request.Cantidades[i])
                            throw new Exception($"Stock insuficiente para el producto {producto.Nombre}.");

                        decimal precioUnitario = producto.Precio;
                        decimal subtotal = precioUnitario * request.Cantidades[i];
                        total += subtotal;

                        detalles.Add(new DetallePedido
                        {
                            ProductoId = producto.Id,
                            Cantidad = request.Cantidades[i],
                            PrecioUnitario = precioUnitario
                        });

                        producto.Stock -= request.Cantidades[i];

                        await _productoRepo.UpdateAsync(producto);
                    }

                    var pedido = new Pedido
                    {
                        ClienteId = request.ClienteId,
                        Cliente = cliente,
                        FechaPedido = DateTime.Now,
                        Total = total,
                        Estado = "Pendiente",
                        DireccionEnvio = request.DireccionEnvio,
                        Observaciones = request.Observaciones,
                        Detalles = detalles
                    };

                    await _pedidoRepo.AddAsync(pedido);
                    await _pedidoRepo.SaveAsync();


                    await transaction.CommitAsync();

                    return _mapper.Map<PedidoResponse>(pedido);
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
        }

        public async Task<IEnumerable<PedidoResponse>> GetAllAsync()
        {
           var pedidos = await _pedidoRepo.GetAllWithRelationsAsync();
            return _mapper.Map<IEnumerable<PedidoResponse>>(pedidos);
           // return await _pedidoRepo.GetAllWithRelationsAsync();
        }

        public async Task<PedidoResponse?> GetByIdAsync(int id)
        {
            var pedido = await _pedidoRepo.GetByIdWithRelationsAsync(id);
            return pedido == null ? null : _mapper.Map<PedidoResponse>(pedido);
        }
        public async Task<bool> CambiarEstadoAsync(int id, string nuevoEstado)
        {
            var pedido = await _pedidoRepo.GetByIdWithRelationsAsync(id);
            if (pedido == null) return false;

            pedido.Estado = nuevoEstado;
            await _pedidoRepo.UpdateAsync(pedido);
            return true;
        }


        public async Task<List<PedidoResponse>> GetByClienteAsync(int clienteId)
        {
            var pedidos = await _pedidoRepo.GetByClienteIdAsync(clienteId);
            return _mapper.Map<List<PedidoResponse>>(pedidos);
        }
        public async Task<List<VentasMes>> GetVentasPorMesAsync()
        {
            var ventas = await _context.Pedidos
                .Where(p => p.Estado != "Cancelado")
                .Include(p => p.Detalles)
                    .ThenInclude(d => d.Producto)
                .ToListAsync();

            var grouped = ventas
                .GroupBy(p => new { p.FechaPedido.Year, p.FechaPedido.Month })
                .Select(g => new VentasMes
                {
                    Año = g.Key.Year,
                    Mes = g.Key.Month,
                    TotalPedidos = g.Count(),
                    TotalVentas = g.Sum(p => p.Total),
                    ProductoMasVendido = g.SelectMany(p => p.Detalles)
                                          .GroupBy(d => d.Producto!.Nombre)
                                          .OrderByDescending(gr => gr.Sum(x => x.Cantidad))
                                          .FirstOrDefault()?.Key ?? ""
                }).OrderByDescending(v => v.Año).ThenByDescending(v => v.Mes)
                .ToList();

            return grouped;
        }

        // ===============================
        // EXPORT PDF
        // ===============================
        public async Task<byte[]> ExportPedidosPdfAsync()
        {
            try
            {
                QuestPDF.Settings.EnableDebugging = true;
                var pedidos = (await GetAllAsync()).ToList();
                if (!pedidos.Any())
                    throw new Exception("No existen pedidos para generar el reporte.");
                return Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(30);
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontSize(11));

                        // HEADER
                        page.Header().Column(col =>
                        {
                            col.Item().Text("REPORTE DE PEDIDOS")
                                .FontSize(20)
                                .Bold()
                                .FontColor(Colors.Blue.Medium);

                            col.Item().Text($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}")
                                .FontSize(10)
                                .FontColor(Colors.Grey.Darken1);
                        });

                        // CONTENT
                        page.Content().PaddingVertical(10).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(40);   // ID
                                columns.RelativeColumn(2);    // Cliente
                                columns.RelativeColumn(2);    // Email
                                columns.RelativeColumn(2);    // Fecha
                                columns.RelativeColumn(1.5f); // Estado
                                columns.ConstantColumn(50);   // Items
                                columns.RelativeColumn(1);    // Total
                            });

                            // HEADER TABLE
                            table.Header(header =>
                            {
                                string[] headers = { "ID", "Cliente", "Email", "Fecha", "Estado", "Items", "Total" };

                                foreach (var h in headers)
                                {
                                    header.Cell()
                                        .Background(Colors.Grey.Lighten2)
                                        .Padding(6)
                                        .AlignCenter()
                                        .Text(h)
                                        .SemiBold();
                                }
                            });

                            int index = 0;

                            foreach (var p in pedidos)
                            {
                                var background = index % 2 == 0
                                    ? Colors.White
                                    : Colors.Grey.Lighten4;

                                table.Cell().Background(background).Padding(5).AlignCenter().Text(p.Id.ToString());
                                table.Cell().Background(background).Padding(5).Text(p.ClienteNombre ?? "");
                                table.Cell().Background(background).Padding(5).Text(p.ClienteEmail ?? "");
                                table.Cell().Background(background).Padding(5).AlignCenter().Text(p.FechaPedido.ToString("dd/MM/yyyy"));
                                table.Cell().Background(background).Padding(5).AlignCenter().Text(p.Estado ?? "");
                                table.Cell().Background(background).Padding(5).AlignCenter().Text(p.Detalles?.Count.ToString() ?? "0");
                                table.Cell().Background(background).Padding(5).AlignRight().Text($"${p.Total:N2}");

                                index++;
                            }
                        });

                        // FOOTER
                        page.Footer()
                            .AlignCenter()
                            .Text(text =>
                            {
                                text.Span("Página ");
                                text.CurrentPageNumber();
                            });
                    });
                }).GeneratePdf();
            }
            catch (Exception ex)
            {
                throw new Exception("Error generando PDF: " + ex.Message);
            }
        }

        // ===============================
        // EXPORT EXCEL
        // ===============================
        public async Task<byte[]> ExportPedidosExcelAsync()
        {
            var pedidos = await GetAllAsync();

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Pedidos");

            ws.Cell(1, 1).Value = "ID";
            ws.Cell(1, 2).Value = "Cliente";
            ws.Cell(1, 3).Value = "Email";
            ws.Cell(1, 4).Value = "Fecha";
            ws.Cell(1, 5).Value = "Estado";
            ws.Cell(1, 6).Value = "Items";
            ws.Cell(1, 7).Value = "Total";

            int row = 2;

            foreach (var p in pedidos)
            {
                ws.Cell(row, 1).Value = p.Id;
                ws.Cell(row, 2).Value = p.ClienteNombre;
                ws.Cell(row, 3).Value = p.ClienteEmail;
                ws.Cell(row, 4).Value = p.FechaPedido.ToString("dd/MM/yyyy HH:mm");
                ws.Cell(row, 5).Value = p.Estado;
                ws.Cell(row, 6).Value = p.Detalles?.Count ?? 0;
                ws.Cell(row, 7).Value = p.Total;
                row++;
            }

            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            return ms.ToArray();
        }
    }
}
