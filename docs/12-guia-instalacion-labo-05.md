# 12. Guía de instalación en LABO-05

Paso a paso para instalar el middleware en LABO-05 (H13), probarlo sin el equipo y pasarlo al equipo real (H14). Complementa el checklist de [11](11-plan-de-implementacion.md) §4.2. Los scripts están en `tools/deploy/` y viajan en el paquete, en la carpeta `instalacion`.

**Decisiones de MATI (04/12):** el servicio corre con un **usuario de dominio** que puede leer la carpeta compartida de PDF; las migraciones se aplican con `efbundle.exe` (LABO-05 no tiene el SDK de .NET); la web va en el **puerto 8080**.

## 0. Antes de ir: en la PC de desarrollo

1. `dotnet test` y, en `web/`, `npm run lint`, `npm run test` y `npm run build`, todo en verde.
2. Armar el paquete:
   ```powershell
   .\tools\deploy\Publish-LabMiddleware.ps1
   ```
   Deja `artifacts\LabMiddleware-<versión>.zip` con:
   - `app\`: el programa, con el front;
   - `migraciones\efbundle.exe`;
   - `simulador\Bs200eSim.exe`, con los mocks;
   - `instalacion\`: los scripts y la plantilla de configuración;
   - `LEEME-instalacion.md`: esta guía.
3. **Ensayo**: instalar el paquete en la PC de desarrollo con los pasos 3 a 8, en `C:\LabMiddleware-ensayo` y con una base nueva (`-DatabaseName lab_ensayo`). Si algo falla, se corrige y se arma otra versión (`rc2`).
4. Llevar en un pendrive: el zip, el instalador de **PostgreSQL 17** para Windows x64 (bajado con el navegador desde EDB) y esta guía impresa.

## 1. Relevamiento de LABO-05 (se puede hacer antes)

| Qué | Cómo | Dato |
|---|---|---|
| Windows 10 u 11 de 64 bits, actualizado | `winver` | |
| Espacio libre (al menos 5 GB) | Explorador | |
| IP fija 172.16.0.187 | `ipconfig /all` | |
| Zona horaria y hora sincronizada | `w32tm /query /status` | |
| Sin suspensión ni hibernación; UPS | Plan de energía | |
| Cuenta de dominio del servicio | Administrador del dominio | `DOMINIO\usuario` |
| Ruta UNC de la carpeta de PDF y que esa cuenta la pueda **leer** | Explorador con esa cuenta | `\\SERVIDOR\CARPETA` |
| Puerto 8080 libre | `netstat -ano \| findstr :8080` | |
| Subred de los puestos | `ipconfig` en un puesto | por ejemplo `172.16.0.0/24` |
| Destino de los backups (otro disco u otra PC, P-D5) y que la cuenta pueda escribir | | |
| Dónde está ReceptorLis 2.1 y cómo arranca (servicio, inicio de Windows, acceso directo) | | |

## 2. PostgreSQL 17 (como administrador)

1. Instalar PostgreSQL 17 con el instalador de EDB, **sin Stack Builder**. Anotar la clave del usuario `postgres`.
2. En `C:\Program Files\PostgreSQL\17\data\postgresql.conf`, cambiar `listen_addresses = '*'` por `listen_addresses = 'localhost'` (D3) y reiniciar el servicio `postgresql-x64-17`.
3. Verificar: `"C:\Program Files\PostgreSQL\17\bin\pg_isready.exe" -h localhost` responde *accepting connections*.

## 3. Base y roles

Descomprimir el zip (por ejemplo en `C:\Instalar\LabMiddleware-<versión>`) y, desde `instalacion`:

```powershell
.\New-LabDatabase.ps1 -DatabaseName lab_middleware -OwnerPassword '<clave nueva>' -AppPassword '<clave nueva>' -PurgePassword '<clave nueva>'
```

Pide la clave de `postgres`. **Las tres claves son nuevas, no las de desarrollo**; guardarlas en un lugar seguro.

## 4. Instalar el servicio (como administrador)

1. Primera vuelta: copia el programa y la plantilla, y se detiene.
   ```powershell
   .\Install-LabMiddleware.ps1 -ServiceAccount 'DOMINIO\usuario'
   ```
2. Completar `C:\LabMiddleware\app\appsettings.Production.json`:
   - las claves de `lab_app` y `lab_purge`;
   - `PdfFolder:Folder` con la ruta UNC;
   - en `Bs200e:AllowedAddresses`, sumar la IP de la PC desde la que se va a mandar el simulador (paso 7).
   El puerto del equipo queda en **5151** mientras ReceptorLis siga en el 5150.
3. Segunda vuelta, el mismo comando. Pide la clave de `lab_owner` (queda en `C:\LabMiddleware\config\pgpass.conf`, solo para Administradores y la cuenta del servicio) y la de la cuenta del servicio. Termina mostrando el estado de `/api/status`.

Si no arranca: **Visor de eventos > Registros de Windows > Aplicación**, origen `LabMiddleware`. Ahí también queda la versión que corre ("LabMiddleware 1.0.0-rc1 iniciado") y la purga de cada día.

## 5. Firewall (como administrador)

```powershell
.\Set-LabFirewall.ps1 -WorkstationSubnet '172.16.0.0/24' -DeviceAddresses '172.16.0.113','<IP de la PC del simulador>'
```

## 6. Backup diario (como administrador)

```powershell
C:\LabMiddleware\scripts\Register-LabBackupTask.ps1 -ServiceAccount 'DOMINIO\usuario' -Destination '<otro disco o \\OTRA-PC\carpeta>'
```

Corre todos los días a las 6:30, antes de la purga de las 7:00, y guarda 14 días. Probarlo una vez desde el Programador de tareas (clic derecho, *Ejecutar*) y verificar que aparezca el `.backup` en el destino.

## 7. Probar sin el equipo (ReceptorLis sigue funcionando)

1. Desde un puesto: abrir `http://LABO-05:8080`. Se ve la barra de estado.
2. Copiar un PDF de protocolo a la carpeta compartida (con fecha de modificación de menos de 48 h): en unos segundos aparece en **Protocolos**.
3. Desde la PC del simulador (cuya IP está autorizada):
   ```powershell
   .\Bs200eSim.exe scenario 01_167541_rutina --host 172.16.0.187 --port 5151
   ```
   Llegan 12 ACK. Sin el PDF del 167541 quedan en **Esperando protocolo**: alcanza para ver que recibe; con un protocolo manual 167541 (**Crear protocolo a mano**), se asignan.
4. Imprimir la hoja de un protocolo.
5. **Reiniciar LABO-05** y verificar que la web vuelve sola.

## 8. Borrar los datos de prueba

Lo de prueba no se purga solo si queda sin asignar. Antes de pasar al equipo real, con el servicio detenido:

1. `Stop-Service LabMiddleware`
2. Recrear la base: en `psql` como `postgres`, `DROP DATABASE lab_middleware;` y repetir el paso 3 con las **mismas** claves.
3. Vaciar `C:\LabMiddleware\diario` y `C:\LabMiddleware\pdf-copias`.
4. Aplicar las migraciones: `C:\LabMiddleware\scripts\Update-LabDatabase.ps1 -PassFile C:\LabMiddleware\config\pgpass.conf -BundlePath C:\Instalar\LabMiddleware-<versión>\migraciones\efbundle.exe`
5. `Start-Service LabMiddleware`

## 9. Pasar al equipo real (H14, fuera de rutina)

1. Detener y **deshabilitar** ReceptorLis 2.1 (no desinstalarlo). Verificar que el 5150 quedó libre: `netstat -ano | findstr :5150`.
2. En `appsettings.Production.json`: `ListenPort` 5150 y `AllowedAddresses` solo `172.16.0.113`.
3. `.\Set-LabFirewall.ps1 -DevicePort 5150 -WorkstationSubnet '<subred>'` (sin la IP del simulador).
4. `Restart-Service LabMiddleware`.
5. En el equipo, pestaña LIS: IP 172.16.0.187, puerto 5150, "Habilitar LIS" marcado (no cambia nada si ya estaba así).
6. Seguir la sesión de prueba de [11](11-plan-de-implementacion.md) H14 y [08](08-pruebas-y-riesgos.md) §2.5. Prioridad: **forzar una dilución automática** y guardar los bytes.

## 10. Actualizar a una versión nueva

Con el equipo en espera (mientras el servicio está detenido no hay ACK):

1. Armar el paquete nuevo (paso 0) y descomprimirlo en LABO-05.
2. Desde su `instalacion`, como administrador: `.\Update-LabMiddleware.ps1`. Detiene el servicio, hace un backup, reemplaza el programa (conserva la configuración), migra, inicia y verifica.

## 11. Vuelta atrás

- **A ReceptorLis (en minutos):** `Stop-Service LabMiddleware`, `Set-Service LabMiddleware -StartupType Disabled`, habilitar e iniciar ReceptorLis 2.1. El equipo no necesita cambios: sigue mandando a 172.16.0.187:5150. Volver a pegar tickets.
- **A la versión anterior del middleware:** detener el servicio, restaurar el backup previo a la actualización en una base vacía (`Restore-LabDatabase.ps1`) y correr `Update-LabMiddleware.ps1` desde el paquete anterior.
