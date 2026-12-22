using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SteamSleep
{
    // Estado de un juego según su archivo appmanifest_<id>.acf
    public class Juego
    {
        public string Nombre;
        public string Manifiesto;
        public int Estado;
        public long BytesTotales;
        public long BytesDescargados;

        // StateFlags = 4 significa completamente instalado
        public bool Instalado => Estado == 4;

        public override string ToString() => Instalado ? Nombre + "  (instalado)" : Nombre;
    }

    public static class SteamLibrary
    {
        // Devuelve null si el archivo no se puede leer en este momento
        public static Juego Leer(string ruta)
        {
            try
            {
                string texto;
                // FileShare permite leer aunque Steam tenga el archivo abierto para escribir
                using (var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read,
                                                  FileShare.ReadWrite | FileShare.Delete))
                using (var lector = new StreamReader(flujo))
                    texto = lector.ReadToEnd();

                string nombre = Valor(texto, "name");
                if (nombre == null || !int.TryParse(Valor(texto, "StateFlags"), out int estado))
                    return null;

                long.TryParse(Valor(texto, "BytesToDownload"), out long total);
                long.TryParse(Valor(texto, "BytesDownloaded"), out long descargados);

                return new Juego
                {
                    Nombre = nombre, Manifiesto = ruta, Estado = estado,
                    BytesTotales = total, BytesDescargados = descargados
                };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // Extrae el valor de una línea con el formato  "clave"   "valor"
        private static string Valor(string texto, string clave)
        {
            var m = Regex.Match(texto, "\"" + clave + "\"\\s+\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        // Lista los juegos de una carpeta steamapps; primero los pendientes
        public static List<Juego> Listar(string carpeta)
        {
            if (!Directory.Exists(carpeta)) return new List<Juego>();
            return Directory.GetFiles(carpeta, "appmanifest_*.acf")
                .Select(Leer)
                .Where(j => j != null)
                .OrderBy(j => j.Instalado)
                .ThenBy(j => j.Nombre)
                .ToList();
        }
    }
}
