using api_joyeria.DTOs.Responses;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace api_joyeria.Data.Service
{
    public class PdfService
    {
        public byte[] GenerarPdfPedidos(List<PedidoResponse> pedidos)
        {
            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Margin(30);

                    // HEADER
                    page.Header().Column(col =>
                    {
                        col.Item().Text("REPORTE DE PEDIDOS")
                            .FontSize(22)
                            .Bold()
                            .FontColor(Colors.Blue.Medium);

                        col.Item().Text($"Fecha de generación: {DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(10)
                            .FontColor(Colors.Grey.Darken1);
                    });

                    // CONTENT
                    page.Content().PaddingVertical(10).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(40);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                        });

                        // Table header
                        table.Header(header =>
                        {
                            string[] headers = { "ID", "Cliente", "Email", "Fecha", "Estado", "Items", "Total" };

                            foreach (var h in headers)
                            {
                                header.Cell()
                                    .Background(Colors.Grey.Lighten2)
                                    .Padding(5)
                                    .Text(h)
                                    .Bold();
                            }
                        });

                        int index = 0;

                        foreach (var p in pedidos)
                        {
                            var background = index % 2 == 0
                                ? Colors.White
                                : Colors.Grey.Lighten4;

                            table.Cell().Background(background).Padding(5).Text(p.Id.ToString());
                            table.Cell().Background(background).Padding(5).Text(p.ClienteNombre);
                            table.Cell().Background(background).Padding(5).Text(p.ClienteEmail);
                            table.Cell().Background(background).Padding(5).Text(p.FechaPedido.ToString("dd/MM/yyyy HH:mm"));
                            table.Cell().Background(background).Padding(5).Text(p.Estado);
                            table.Cell().Background(background).Padding(5).Text(p.Detalles?.Count.ToString() ?? "0");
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
    }
}