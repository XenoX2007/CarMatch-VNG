namespace CarMatch.Core
{
    /// <summary>Bảng chữ trong file màn -> tên màu. Cùng bảng với COLORS trong Tools/level_solver.py.</summary>
    public static class CarColors
    {
        /// <summary>Tên màu, hoặc null nếu chữ không phải là xe.</summary>
        public static string FromLetter(char letter)
        {
            switch (letter)
            {
                case 'R': return "red";
                case 'B': return "blue";
                case 'G': return "green";
                case 'Y': return "yellow";
                case 'P': return "purple";
                case 'O': return "orange";
                case 'K': return "pink";
                case 'C': return "cyan";
                case 'N': return "brown";
                case 'W': return "white";
                default: return null;
            }
        }
    }
}
