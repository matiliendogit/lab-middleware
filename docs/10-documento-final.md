# 10. Documento final del diseño (consolidado)

Versión 1.0, 30/11/2026. Resume en un solo lugar lo decidido y lo pendiente para el **middleware de laboratorio, alcance BS-200E**. El detalle y la justificación de cada punto están en los documentos 01 a 09. Si este resumen y un documento de detalle difieren, **vale el de detalle**: hay que corregir este.

Estado: **el diseño alcanza para empezar la implementación.** Lo pendiente no bloquea ningún hito del plan ([11](11-plan-de-implementacion.md)); se resuelve en la sesión de prueba con el equipo o antes de pasar a la rutina.

## 1. Qué hace el sistema

1. **Recibe** los resultados del BS-200E por red (TCP, HL7 2.3.1). Guarda los bytes exactos en disco y confirma (ACK) en milisegundos, sin depender de la base ni de la web.
2. **Lee** los PDF de protocolo que el personal imprime a mano en una carpeta compartida. Arma un protocolo virtual con las determinaciones pedidas, expandiendo los paneles (hepatograma) con un catálogo.
3. **Cruza** resultados y protocolos en cualquier orden de llegada. Asigna solo cuando la coincidencia es exacta y única; el resto lo propone y lo confirma el operador.
4. **Permite editar** con marca y sin perder el original: factor de dilución, corrección, dudoso, elección entre repeticiones.
5. **Genera una hoja por protocolo** (PDF o impresión), también parcial, con coma decimal y una sola marca para lo editado. Los bioquímicos pasan esos valores al LIS, que sigue siendo la fuente de verdad.
6. **Conserva** los datos por jornada (7:00 a 7:00) entre 24 y 48 h, y nunca borra solo lo que está sin resolver.

## 2. Arquitectura en una página

| Pieza | Decisión | Detalle |
|---|---|---|
| Forma | Un servicio de Windows (monolito modular) con la API y el front compilado incluidos | [02](02-arquitectura-general.md) |
| Plataforma | .NET 10 LTS, Windows 10 de 64 bits | D4, Q20 |
| Base | PostgreSQL local, solo `localhost` | D3, [03](03-modelo-de-datos.md) |
| PC host | LABO-05 por ahora (172.16.0.187); todo lo que depende de la PC va en configuración | D29 |
| Equipo | BS-200E en PC-GEMATEC (172.16.0.113), cliente TCP al puerto 5150 | Base §2, [04](04-adaptador-bs200e.md) |
| Web | **Front React + TypeScript (Vite)** separado, que consume una **API REST** de ASP.NET Core con contrato OpenAPI; la API sirve el front compilado desde el mismo servicio (D31, 01/12). En la LAN, hasta 4 puestos, sin usuarios. Componentes MUI con paleta blanco, gris y azul (D32) | D1, D12, D31, D32, [07](07-interfaz-y-salida.md) |
| PDF | PdfPig para leer; la hoja es una vista imprimible del navegador, sin biblioteca de PDF (03/12) | D4, [05](05-entrada-de-protocolos-pdf.md) |
| Datos | Capa inmutable (bytes y lo recibido) y capa de interpretación editable con historial | D6, [03](03-modelo-de-datos.md) |
| Fronteras | Adaptador por equipo, entrada de pedidos, núcleo, salidas | [02](02-arquitectura-general.md) §3 |

```mermaid
flowchart LR
  EQ["BS-200E"] -->|TCP 5150| AD["Adaptador BS-200E"]
  AD --> DI[("Diario en disco")]
  AD -->|ACK| EQ
  DI --> NU["Núcleo: agrupación, cruce,<br/>interpretación, revisión"]
  PDF[/"Carpeta de PDF"/] --> LE["Lector de protocolos"] --> NU
  NU <--> DB[("PostgreSQL")]
  NU --> API["API REST"] --> WEB["Front React (4 puestos)"]
  NU --> HO["Hoja por protocolo"]
```

## 3. Decisiones vigentes

Numeración de [01](01-vision-alcance-decisiones.md) §3. Las tachadas o cerradas ahí no se repiten.

### Recepción del equipo
- ACK idéntico al del manual, después de guardar los bytes y antes de cualquier tarea lenta (R8 a R13, D5).
- Nunca se responde rechazo (`AE`/`AR`): lo que no se entiende se confirma igual y va a revisión ([04](04-adaptador-bs200e.md) §3).
- Lectura de `PID-5` ([04](04-adaptador-bs200e.md) §4.1): protocolo base, varios protocolos (`167604/5`, `167599/600`, hasta 3; el sufijo reemplaza los últimos dígitos) (D26), dilución `DIL 1/N` (D25), texto extra.
- Controles de calidad (`MSH-16` = 2) separados, **nunca** asignados a un protocolo; el modelo queda listo para la fase futura de controles internos (R15, [03](03-modelo-de-datos.md) §3).

### Protocolos
- PDF de "Microsoft Print To PDF", generados a mano por administrativos, técnicos y bioquímicos, con nombre libre. **La identificación sale solo del contenido** (Q11).
- Lectura por **rótulos de anclaje** y renglones, no por coordenadas fijas (D17).
- Número de protocolo **único**, no se reinicia; la fecha no se usa para cruzar (D27).
- Catálogo de prácticas: simples, paneles (hepatograma 481 = GOT, GPT, FAL, BT, BD, BI) y administrativas (acto bioquímico, no se imprime) ([05](05-entrada-de-protocolos-pdf.md) §5).

### Cruce
- Asignación automática **solo** con coincidencia exacta y única (D30). Varios protocolos en `PID-5` o apellido que no coincide: propuesta y confirmación del operador.
- Varias muestras con el mismo protocolo son normales y **no bloquean** (D24, reemplaza R22).
- Dos resultados para la misma determinación: se conservan ambos y elige el operador (R18).
- Variantes de reactivo (Biotécnica, Wiener, GT Lab) con **código propio cada una**, cargado explícito; una variante deshabilitada va a "sin asignar" (D22).
- El equipo calcula BI, LDLc, no HDL, clearance, Ca corregido y Ca iónico. **El middleware no calcula nada**; si se edita un operando, la calculada pasa a revisión (D23).
- LDL: una sola determinación; criterio de la calculada TG < 150 y 70 < LDL < 120; si llegan calculada y directa, se preselecciona la directa y confirma el operador ([06](06-cruce-y-asignacion.md) §6bis).
- Muestra diluida (`DIL 1/5`): factor **propuesto**, aplicado solo al confirmar; mientras tanto, pendiente en la hoja (D25).
- Dilución automática del equipo: nunca definitiva sin confirmar; va a revisión y se prefiere la dilución manual. El receptor guarda todos los resultados que lleguen de una misma prueba (D33).

### Edición y salida
- Factor de dilución en campo dedicado ("multiplicar por"); no se tipea el valor (D8).
- Todos editan, sin identificar al operador (D10, D12); el campo existe para agregarlo después.
- Hoja: una por protocolo, orden del PDF, **coma decimal** sin separador de miles, una sola marca para lo editado, "pend." para lo que falta, "PARCIAL" visible, pie "documento de trabajo" (D9, D13 a D15, D21).

### Interfaz
- Front React separado + API REST del backend .NET, en el mismo repositorio y el mismo servicio (D31). Reemplaza a Blazor Server por la visión a largo plazo (LIS híbrido y app de stock PWA, [01](01-vision-alcance-decisiones.md) §2).
- Los valores viajan como texto y el front no calcula (K28).
- Componentes **MUI**, paleta apta para salud en blanco, gris y azul, contraste WCAG AA y el color nunca como única señal (D32, [07](07-interfaz-y-salida.md) §1.1).

### Operación
- Jornada de 7:00 a 7:00; a las 7:00 del día D se purga la jornada D-2, diario incluido; nunca se purga lo que esté sin asignar, en revisión o esperando protocolo, y se avisa en la barra de estado (D20, H12).
- ReceptorLis 2.1 se apaga cuando arranca el middleware: no pueden escuchar los dos el puerto 5150 (P-D8).

## 4. Pendientes

### 4.1 Se resuelven en la sesión de prueba con el equipo (hito H14)

| Pendiente | Origen |
|---|---|
| Qué llega cuando se repite una prueba | P5 base, P-D3 |
| Qué transmite el equipo cuando diluye y repite solo (¿valor parcial, marca, nada hasta el final?) | P-D2, D33 |
| Qué transmite para orina de 24 h, clearance (¿Diuresis 1931 y Crea Suero 1921?) y Ca corregido | Q19 |
| Qué hace sin ACK o con ACK tarde (la pantalla muestra "Lím tiem espe respu: 5") | P8 base, [09](09-mapeo-codigos-bs200e.md) §3.4 |
| Si `OBX-3` trae `015` o `15` | Q25 |
| Qué llega en `OBR-2` con "Cód bar" vacío; tildes y ñ; reinicio de `MSH-10` y `OBR-3` | P1 a P3 base |
| Número de prueba en los controles (ALB 86 contra 015) | Q24 |
| Volumen de rutina | P9 base |

### 4.2 Antes de pasar a la rutina

| Pendiente | Quién |
|---|---|
| Unidades, decimales y redondeo de las pruebas que no están en los informes de ejemplo | Laboratorio, con la pantalla *Parámetr* del equipo (P-D4, P10 base) |
| Verificar los códigos de práctica "sin verificar" (25 pruebas, ácido úrico 905 y CPK 190 incluidos; antes decía 18, pero no contaba las calculadas, las tipeadas, las 3 de LDL ni PCR GT LAB: corregido en H6, 03/12) | Se verifican solos con protocolos reales (D28) |
| ~~Licencia de QuestPDF~~ | **Cerrado (03/12):** la hoja se imprime desde el navegador, sin QuestPDF (K13, H11) |
| Backups de PostgreSQL: destino (otro disco u otra PC). Los scripts ya están (H12): falta elegir dónde | Laboratorio (P-D5) |
| Impresora | Laboratorio (Q10); no bloquea: se imprime desde el navegador |
| ~~Datos del paciente en la hoja~~ | **Decisión de MATI (03/12):** número, fecha, paciente, edad, médico, obra social y renglón libre (Q7, H11) |
| Rangos de referencia: no definidos y el equipo no los tiene; no se marca "fuera de rango" | Laboratorio (P-D9) |
| Tiempo de "esperando protocolo" a "sin asignar" | Propuesta por defecto: 2 h ([06](06-cruce-y-asignacion.md) §3) |

### 4.3 Riesgos aceptados por decisión
- Sin identificación del operador: la auditoría dice qué y cuándo, no quién (D12, K6).
- Sin la revisión de R22, dos pacientes con el mismo número tipeado solo se detectan si el apellido tipeado no coincide (D24, K16).
- La hoja con una sola marca no distingue dilución de corrección (D9).

## 5. Mapa de documentos

| Doc | Para qué |
|---|---|
| [00](00-indice-y-glosario.md) | Índice, marcas, glosario |
| [01](01-vision-alcance-decisiones.md) | Registro completo de decisiones, pendientes y preguntas con su historia |
| [02](02-arquitectura-general.md) | Módulos, contratos, flujo, despliegue, red, stack |
| [03](03-modelo-de-datos.md) | Esquema, auditoría, retención por jornada |
| [04](04-adaptador-bs200e.md) | Marco, ACK, parseo, `PID-5`, trazabilidad R1 a R38 |
| [05](05-entrada-de-protocolos-pdf.md) | Formato real del PDF, extracción, catálogo |
| [06](06-cruce-y-asignacion.md) | Cruce, sugerencias, repeticiones, diluciones, variantes, calculadas |
| [07](07-interfaz-y-salida.md) | Pantallas y hoja |
| [08](08-pruebas-y-riesgos.md) | Escenarios de prueba y riesgos |
| [09](09-mapeo-codigos-bs200e.md) | Los 46 códigos del equipo |
| [11](11-plan-de-implementacion.md) | Plan de implementación por hitos y despliegue |
| [12](12-guia-instalacion-labo-05.md) | Guía paso a paso para instalar, probar, actualizar y volver atrás en LABO-05 (H13) |
| [RESUMEN](RESUMEN-CONTEXTO-PROYECTO.md) | Resumen compacto para pegar como contexto en otra conversación |
