namespace api_joyeria.DTOs.Responses
{
    public class VentasMes
    {
        public int Año { get; set; }
        public int Mes { get; set; }
        public int TotalPedidos { get; set; }
        public decimal TotalVentas { get; set; }
        public string ProductoMasVendido { get; set; } = string.Empty;
    }
}