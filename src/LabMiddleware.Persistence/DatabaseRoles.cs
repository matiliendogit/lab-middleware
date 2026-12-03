namespace LabMiddleware.Persistence;

/// <summary>
/// Roles de PostgreSQL (doc 03 §1). Los crea tools/deploy/create-database.sql; los permisos sobre cada tabla
/// los dan las migraciones.
/// </summary>
public static class DatabaseRoles
{
    /// <summary>El servicio: lee e inserta, pero no edita ni borra lo recibido.</summary>
    public const string Application = "lab_app";

    /// <summary>La purga de retención (H12): es el único que puede borrar.</summary>
    public const string Purge = "lab_purge";
}
