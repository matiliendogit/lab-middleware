# Resumen de contexto: middleware de laboratorio (BS-200E)

Actualizado al 01/12/2026. Resumen autocontenido para usar como contexto. El detalle está en `docs/00` a `docs/11`; si difieren, vale el detalle.

## Objetivo
Capa intermedia entre el autoanalizador de química **Mindray BS-200E** y el LIS existente. Recibe resultados por TCP/HL7 2.3.1, lee los PDF de protocolo que el personal imprime a una carpeta compartida, cruza resultados con protocolos y genera **una hoja por protocolo** (PDF o impresión). **No es fuente de verdad:** los bioquímicos pasan los valores al LIS y validan ahí. Elimina transcripción manual y tickets pegados.

## Visión a largo plazo (no es alcance de la v1)
LIS completo híbrido (local + web) con interfaces a equipos, más app de stock como PWA móvil, con un front React compartido. Justifica tecnologías que no cierren puertas, no construirlo ahora.

## Stack y decisiones clave
- Web interna en la LAN, 4 puestos, sin usuarios (D1, D10, D12). Un servicio de Windows, monolito modular (D2).
- .NET 10 LTS, Windows 10 x64 (D4). PostgreSQL local solo en `localhost` (D3). PdfPig para leer PDF; QuestPDF o equivalente para la hoja (licencia a verificar).
- **D31 (01/12):** front **React + TypeScript (Vite)** en `web/` del mismo repo, consume una **API REST** ASP.NET Core con contrato OpenAPI; la API sirve el front compilado (sin Node en producción). SignalR solo para avisos de cambio si hace falta. Reemplazó a Blazor Server por la visión PWA/híbrida.
- **D32:** componentes **MUI**, paleta apta para salud blanco, gris y azul (primary `#1565C0`, fondo `#F5F7FA`, texto `#1F2933`), estados con contraste WCAG AA y siempre con texto o ícono. Tema en `docs/07` §1.1.
- Host: LABO-05 (172.16.0.187) por ahora; todo lo dependiente de la PC va en `appsettings` (D29). El equipo (172.16.0.113) es cliente TCP al puerto 5150; ReceptorLis 2.1 se apaga al pasar a producción.

## Arquitectura
Adaptador BS-200E → **diario en disco** (bytes con escritura forzada) → **ACK** → cola interna → núcleo (normalización, agrupación por muestra, cruce, interpretación, revisión) → PostgreSQL → API → front y hoja. El ACK nunca espera a la base ni a la web; es byte a byte el del manual y nunca `AE`/`AR`. Recuperación idempotente desde el diario. Interfaces solo en fronteras reales: adaptador de equipo, entrada de pedidos, reloj, acceso a datos.

## Modelo de datos
Dos capas (D6): **inmutable** (bytes y mensaje tal como llegó) y **de interpretación** editable con historial (asignación, valor mostrado, factor, marca, motivo). Ediciones crean versiones; el original siempre queda. Campo operador previsto pero vacío. Mapeo de pruebas y catálogo de prácticas (paneles, p. ej. hepatograma 481) editables.

## Reglas de negocio confirmadas
- Asignación automática **solo con coincidencia exacta y única** (D30); el resto, "sin asignar" con sugerencias y confirmación.
- Protocolo tipeado en `PID-5`. Varios protocolos `167604/5` (el sufijo reemplaza los últimos dígitos, hasta 3): nunca automático (D26). Número único, no se reinicia (D27).
- `DIL 1/N`: factor **propuesto**, se aplica al confirmar (D25, D8). Varias muestras por protocolo son normales (D24).
- **Dilución automática** (el equipo diluye y repite solo si excede el rango de cuantificación): los bioquímicos no confían en ella y prefieren `DIL 1/N`. Nunca definitiva sin confirmar: va a revisión; el receptor guarda todo y no supone un resultado por prueba (D33).
- El **equipo calcula** BI, LDLc, no HDL, clearance, Ca corregido e iónico; el middleware no calcula (D23). **LDL** es una sola determinación: calculada válida si TG < 150 y 70 < LDL < 120; si llegan calculada y directa, se preselecciona la directa.
- Códigos como texto exacto. Código del equipo = código LIS salvo choque; las variantes Wiener suelen ser código + un dígito (UREA 902 → 9021), pero no siempre: se mapean explícitas (D22, D28).
- Controles (`MSH-16`=2) aparte, nunca asignados. Decimales `decimal` e invariante; coma sin miles en pantalla y hoja (D21); el front no hace aritmética.
- Jornada 7:00 a 7:00; a las 7:00 del día D se purga D-2; nunca lo sin resolver (D20).
- **Datos de prueba reales fuera de git** (`datos-locales/`); en git solo mocks sintéticos.

## Pendientes y supuestos sin verificar
Qué transmite el equipo en una repetición y en una dilución automática (prioridad en H14); rangos de referencia (no definidos ni en el equipo: no se marca fuera de rango, P-D9); orina 24 h, clearance y Ca corregido; comportamiento sin ACK; `015` o `15` en `OBX-3`; "Cód bar" vacío, tildes y ñ; código de controles (ALB 86); volumen; unidades y redondeo; 18 códigos sin verificar; licencia QuestPDF; destino de backups; formato de `crudo_*.bin`. La mayoría se resuelve en la sesión con el equipo (H14).

## Estado actual
Diseño cerrado. H0 (esqueleto), H1 (pruebas de los datos de prueba), H2 (marco y ACK), H3 (parser HL7 y lector de `PID-5`, este en el dominio) y H4 (receptor TCP con diario en JSON Lines, reloj `TimeProvider`, y la herramienta `Bs200eSim`) terminados el 02/12. H5 (base PostgreSQL con EF Core, roles, capa inmutable e ingesta desde el diario con recuperación) terminado el 03/12. H6 (catálogo de prácticas y mapeo de las 46 pruebas del BS-200E, semilla en JSON cargada por migración) terminado el 03/12. H7 (lector de PDF por rótulos con validación estricta, sondeo de la carpeta compartida, copia local y guardado en `pdf_document`) terminado el 03/12. H8a (protocolos virtuales desde los PDF) y H8b (muestras, asignación automática exacta y única, duplicados, diluciones, varios protocolos, espera de 2 h) terminados el 03/12. H8c (sugerencias de protocolos parecidos, apellido que no coincide, criterios de la LDL calculada y del calcio corregido) terminado el 03/12. H9a (versiones del valor con factor, corrección, dudoso y volver al original; elegir en duplicados; confirmar diluciones; operando modificado; auditoría de solo agregado; concurrencia entre puestos) terminado el 03/12. H9b (asignación a mano de un resultado o de una muestra, desasignar, descartar, protocolos manuales y edición del número con re-cruce) terminado el 03/12. H10a (API REST con OpenAPI en `api/openapi.json`, valores como texto con coma y decimales del mapeo, puesto en la auditoría) terminado el 03/12; H10b (front React en `web/`: protocolos, detalle con acciones y bandeja) terminado el 03/12; H10c (muestras, controles, configuración y protocolos a mano) terminado el 03/12; falta la prueba manual guiada de MATI para cerrar H10. H11 (hoja como vista imprimible en el navegador, sin QuestPDF, con registro de impresiones y aviso de "cambió desde la impresión") terminado el 03/12, falta que MATI apruebe la hoja. H12 (purga por jornada con `lab_purge`, que nunca borra lo sin resolver, y scripts de backup y restauración) terminado el 03/12; falta que MATI restaure un backup. H13 en la PC de desarrollo (servicio de Windows, paquete `Publish-LabMiddleware.ps1`, scripts de instalación y guía `docs/12`) terminado el 04/12, versión `v1.0.0-rc1`; falta el ensayo como administrador y la instalación en LABO-05. Después, H14 y H15 con el equipo. Plan en `docs/11`: hitos H0 a H15, uno por vez, con Claude Code en la PC de MATI. Repositorio en `d:\Proyectos\lab-middleware`, remoto privado en GitHub, ramas `main` y `develop` (02/12). Código en inglés, pruebas con NUnit, 6 proyectos (`Reports` se quitó en H11), PostgreSQL 17.
