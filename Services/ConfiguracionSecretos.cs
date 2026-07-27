namespace TechStoreMVC.Services
{
    /// <summary>
    /// Resuelve la cadena de conexión sin que ninguna credencial viva en el
    /// repositorio.
    ///
    /// Orden de precedencia (gana el primero que exista):
    ///   1. <c>ConnectionStrings:DefaultConnection</c> completa
    ///      — variable de entorno <c>ConnectionStrings__DefaultConnection</c>
    ///      o secreto de Docker con ese mismo nombre de archivo.
    ///   2. Composición a partir de <c>Database:Host/Port/Name/User</c>
    ///      (que sí pueden vivir en appsettings.json por no ser secretos) más
    ///      <c>Database:Password</c>, que solo llega por user-secrets, variable
    ///      de entorno o <c>/run/secrets/Database__Password</c>.
    ///
    /// Si no hay contraseña por ninguna vía, se aborta el arranque con un
    /// mensaje explícito: es preferible no levantar a levantar con una
    /// credencial por defecto escrita en el código.
    /// </summary>
    public static class ConfiguracionSecretos
    {
        public const string RutaSecretosDocker = "/run/secrets";

        public static string ResolverCadenaConexion(IConfiguration configuracion)
        {
            var completa = configuracion.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrWhiteSpace(completa))
                return completa;

            var host = configuracion["Database:Host"] ?? "localhost";
            var puerto = configuracion["Database:Port"] ?? "5432";
            var nombre = configuracion["Database:Name"] ?? "techstoredb";
            var usuario = configuracion["Database:User"] ?? "postgres";
            var clave = configuracion["Database:Password"];

            if (string.IsNullOrWhiteSpace(clave))
            {
                throw new InvalidOperationException(
                    "No hay credenciales de base de datos. Define una de estas opciones:\n" +
                    "  dotnet user-secrets set \"Database:Password\" \"<clave>\"\n" +
                    "  variable de entorno Database__Password\n" +
                    "  variable de entorno ConnectionStrings__DefaultConnection con la cadena completa\n" +
                    "  secreto de Docker montado en /run/secrets/Database__Password\n" +
                    "Consulta la seccion 'Configuracion de secretos' del README.");
            }

            return $"Host={host};Port={puerto};Database={nombre};Username={usuario};Password={clave}";
        }

        /// <summary>Cadena apta para logs: enmascara la contraseña.</summary>
        public static string Enmascarar(string cadenaConexion)
        {
            var partes = cadenaConexion.Split(';', StringSplitOptions.RemoveEmptyEntries);
            var seguras = partes.Select(p =>
                p.TrimStart().StartsWith("Password", StringComparison.OrdinalIgnoreCase)
                    ? "Password=********"
                    : p.Trim());
            return string.Join(';', seguras);
        }
    }
}
