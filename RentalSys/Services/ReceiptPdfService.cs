using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class ReceiptPdfService : IReceiptPdfService
    {
        public byte[] GenerateReceipt(Order order)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontSize(11));

                    page.Header().Column(col =>
                    {
                        col.Item().Text("RentalSys").FontSize(20).Bold();
                        col.Item().Text("Payment Receipt").FontSize(14).SemiBold();
                        col.Item().PaddingTop(5).LineHorizontal(1);
                    });

                    page.Content().PaddingVertical(15).Column(col =>
                    {
                        col.Spacing(8);

                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text(text =>
                            {
                                text.Span("Order Number: ").SemiBold();
                                text.Span(order.OrderNumber);
                            });
                            row.RelativeItem().AlignRight().Text(text =>
                            {
                                text.Span("Date: ").SemiBold();
                                text.Span(order.CreatedAt.ToString("dd MMM yyyy"));
                            });
                        });

                        col.Item().Text(text =>
                        {
                            text.Span("Billed To: ").SemiBold();
                            text.Span($"{order.Tenant?.FirstName} {order.Tenant?.LastName} ({order.Tenant?.Email})");
                        });

                        col.Item().PaddingTop(10).LineHorizontal(0.5f);

                        col.Item().PaddingTop(10).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(3);
                                columns.RelativeColumn(1);
                                columns.RelativeColumn(1);
                                columns.RelativeColumn(1);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Text("Property").SemiBold();
                                header.Cell().Text("Period").SemiBold();
                                header.Cell().Text("Units").SemiBold();
                                header.Cell().AlignRight().Text("Amount").SemiBold();
                            });

                            table.Cell().Text(order.Property?.Title ?? "-");
                            table.Cell().Text($"{order.StartDate:dd/MM/yy} - {order.EndDate:dd/MM/yy}");
                            table.Cell().Text(order.Units.ToString());
                            table.Cell().AlignRight().Text(order.TotalAmount.ToString("C"));
                        });

                        col.Item().AlignRight().Text(text =>
                        {
                            text.Span("Subtotal: ").SemiBold();
                            text.Span(order.SubTotal.ToString("C"));
                        });

                        col.Item().AlignRight().Text(text =>
                        {
                            text.Span($"Tax ({order.TaxRate}%): ").SemiBold();
                            text.Span(order.TaxAmount.ToString("C"));
                        });

                        col.Item().PaddingTop(5).AlignRight().Text(text =>
                        {
                            text.Span("Total Paid: ").SemiBold().FontSize(13);
                            text.Span(order.TotalAmount.ToString("C")).Bold().FontSize(13);
                        });

                        col.Item().PaddingTop(5).AlignRight().Text($"Payment Status: {order.PaymentStatus}");

                        if (!string.IsNullOrEmpty(order.StripePaymentIntentId))
                        {
                            col.Item().PaddingTop(5).AlignRight()
                                .Text($"Reference: {order.StripePaymentIntentId}")
                                .FontSize(9).FontColor(Colors.Grey.Darken1);
                        }
                    });

                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.Span("Thank you for booking with RentalSys.")
                            .FontSize(9).FontColor(Colors.Grey.Darken1);
                    });
                });
            });

            return document.GeneratePdf();
        }
    }
}