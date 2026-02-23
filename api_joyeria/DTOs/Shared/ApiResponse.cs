namespace api_joyeria.DTOs.Shared
{
    public class ApiResponse<T>
    {
        public bool Success { get; set; } = true;
        public string? Message { get; set; }
        public T? Data { get; set; }
        // 🔹 CONSTRUCTOR VACÍO
        public ApiResponse() { }

        // 🔹 CONSTRUCTOR CON DATA (ESTE FALTA)
        public ApiResponse(T data)
        {
            Success = true;
            Data = data;
        }
    }

}
