// Textes d'aide generes pour brancher les couleurs dans l'editeur de LED de SimHub (voir INTEGRATION_WIND_DASHLEDS.md).
using System.Text;

namespace Avix.DashLeds
{
    internal static class LedHelp
    {
        public const string Prefix = "AviX.DashLeds.";

        public static string Formulas(int count)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// Formule JavaScript (case \"utiliser javascript\" cochée) pour la LED n :");
            sb.AppendLine("return $prop('" + Prefix + "Led01Color');");
            sb.AppendLine("// Formule NCalc (sans JavaScript) :");
            sb.AppendLine("[" + Prefix + "Led01Color]");
            sb.AppendLine();
            sb.AppendLine("// Liste des " + count + " propriétés (une par LED physique) :");
            for (int i = 1; i <= count; i++) sb.AppendLine(Prefix + "Led" + i.ToString("00") + "Color");
            return sb.ToString();
        }
    }
}
