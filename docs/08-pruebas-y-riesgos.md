# 08. Pruebas y riesgos

## 1. Principio

Las pruebas se hacen con **los bytes reales del equipo, anonimizados** (anexo A de la base), no con el simulador del receptor 2.1, que genera segmentos con otra cantidad de separadores **[Hecho]** (R38). Antes de usar el simulador para algo, hay que corregirlo para que reproduzca el formato real, o reemplazarlo por uno que reenvíe archivos crudos.

## 2. Niveles de prueba

### 2.1 Adaptador (sin equipo)

| Prueba | Datos | Qué se verifica | Req |
|---|---|---|---|
| Parseo de los 4 mensajes | Anexo A | Cada campo de la tabla de la sección 6 de la base, con sus valores | R7, R19, R23 |
| Valores decimales con cultura es-AR | Anexo A | `32.643943` se lee como 32,643943 y no como 32643943 | R24 |
| ACK byte a byte | Anexo A → Anexo B | Idéntico salvo `MSH-7` | R9, R13 |
| Mensaje partido | Anexo A cortado en 1, 2 y N bytes por lectura | Mismo resultado que entero | R5 |
| Mensajes pegados | Los 4 mensajes en una sola lectura | 4 mensajes, 4 ACK en orden | R5 |
| Bytes fuera de marco, marco sin cierre, `0x0B` dentro de mensaje | Sintéticos | Se guardan, no se responden, se registran | R5, R8 |
| Control de calidad | Mensaje del 5/11 (sección 7 de la base), con marco | Va a `control_recibido`, nunca a pacientes | R14, R15 |
| `PID-5` variantes | `900001 xx`, `900001xx`, `900001 PEREZ H12`, `PEREZ 900001`, vacío | Protocolo extraído o revisión | R19, R20 |
| Tipo de mensaje distinto de `ORU^R01` | Sintético | Sin ACK, registrado | R10 |
| Campos de menos | Anexo A con segmentos recortados | Campos ausentes vacíos, sin error | R7 |

### 2.2 Durabilidad

| Prueba | Qué se verifica | Req |
|---|---|---|
| Cortar el proceso entre el ACK y la base | Al reiniciar, el mensaje se procesa desde el diario, una sola vez | R8, R12 |
| Base detenida durante la recepción | El equipo sigue recibiendo ACK; al volver la base, se pone al día | R11 |
| Disco del diario lleno o sin permiso | No se envía ACK; queda registrado | R12 |
| Web bloqueada o con error | El tiempo de ACK no cambia | R11 |
| Tiempo de ACK | Bajo 40 ms en la PC host, como referencia del 28/11 **[Hecho]** | R11 |

### 2.3 Cruce y asignación

Escenarios con protocolos sintéticos y los resultados del anexo A:

1. PDF antes de los resultados → asignación automática.
2. Resultados antes del PDF → "esperando protocolo" → asignación al llegar el PDF.
3. Número tipeado con un dígito cambiado → sin asignar, con el protocolo correcto como primer candidato.
4. Dos muestras del día con el mismo protocolo (D24) → ambas se cruzan; si coinciden en una determinación, duplicado (R18). Si el apellido del texto extra no coincide con el PDF → sin asignar con aviso.
5. Misma prueba dos veces en la misma muestra → ambos conservados, revisión (R18).
6. Retransmisión de bytes idénticos → "retransmisión probable", no duplicado.
7. Prueba no pedida en el protocolo → sin asignar.
8. Determinación pedida que el BS-200E no hace (cloro 168) → "otro equipo" en la hoja.
9. Factor de dilución sobre varios resultados → valores calculados, marca única en la hoja, original visible.
10. Edición del número de protocolo → re-cruce.
11. Dos puestos editando lo mismo → aviso al segundo.
12. Variante Wiener activa (9021) y Biotécnica deshabilitada (902): llega 9021 → asignada; llega 902 → sin asignar con aviso.
13. LDL calculada con TG 180 → en revisión, "medir LDL directa". Luego llega la directa → caso con la directa preseleccionada.
14. Dilución aplicada a BT después de recibir BI → BI en revisión por operando modificado.
15. Calcio corregido con albúmina 4,2 → aviso "no aplica".
16. Orina de 24 h con el mismo protocolo que el suero → se cruza sin bloquear (D24).
17. `PID-5` = `167604/5` con GLU pedida solo en 167605 → propuesta 167605 preseleccionada, sin asignar hasta confirmar.
18. `PID-5` = `167541 DIL 1/5` con resultado de UREA, y UREA pura ya recibida → duplicado con la diluida preseleccionada y factor ×5 propuesto; la hoja la muestra pendiente hasta confirmar.
19. Variantes de `PID-5`: `167541 DIL1/5`, `167541 dil 1:5`, `167541 DIL`, `167604 1/5`, `167604/5/6` → según Q21 y Q22; lo no reconocido va a revisión.
20. LDL calculada con TG = 150 o LDL = 70 → criterio no cumplido (límites excluidos).
21. Retención: resultado a las 6:50 del 1/12 → sigue visible el 1/12 todo el día y se purga el 2/12 a las 7:00; un resultado "sin asignar" de la jornada D-2 no se purga y queda con aviso; PC apagada a las 7:00 → la purga corre al arrancar.

**Qué hito cubre cada escenario (decisión de MATI, 03/12):**

| Hito | Escenarios |
|---|---|
| H8b | 1, 2, 4 (muestras), 5, 6, 7, 8, 12, 16, 17, 18 y 19, más la dilución automática (D33) y el `replay` de las capturas |
| H8c | 3, 4 (apellido), 13, 15 y 20 |
| H9a | 9, 11 y 14 (valores, concurrencia y operandos) |
| H9b | 10 (edición del número de protocolo) |
| H12 | 21 |

H8a no tiene escenarios de esta lista: tiene sus propias pruebas de protocolos y reimpresiones.

### 2.4 Entrada de PDF

Base: los dos protocolos ficticios del 30/11 (`P 167662 GIMENEZ.pdf`, `P 167541 LEZANO.pdf`). Resultado esperado de cada uno: los campos y la lista de [05](05-entrada-de-protocolos-pdf.md) §2. Casos a agregar: protocolo de varias páginas **[Pendiente]**, sin renglón libre, con código desconocido, misma impresión dos veces (hash distinto, contenido igual), reimpresión con un estudio agregado, archivo a medio copiar, archivo dañado, y un protocolo con nombre del paciente largo (para verificar que las anclas toleran el corrimiento de la columna derecha).

### 2.5 Con el equipo (sesión controlada, fuera de rutina)

Para resolver pendientes de la base que solo se ven con el equipo:

| Objetivo | Pendiente que resuelve |
|---|---|
| Correr una muestra con "Cód bar" vacío, como en la rutina | P1 |
| Nombre con tildes y ñ | P2 |
| Reiniciar el software del equipo y ver `MSH-10` y `OBR-3` | P3 |
| Repetir una prueba | P5, P-D3 |
| Forzar una dilución automática (muestra por encima del rango de cuantificación, por ejemplo un control alto o una muestra concentrada) y guardar **todos** los bytes recibidos: cuántos mensajes llegan, en qué momento, con qué `OBX-5`, `OBX-8` y `OBX-11`, y si hay un valor parcial antes del final | P-D2, D33 |
| Cargar una muestra diluida a mano como en la rutina (`DIL 1/5`) | Verificar D25 |
| Detener el middleware con un resultado en curso y ver qué hace el equipo sin ACK | P8 |
| Una tanda de rutina completa | P9 |

**Advertencia:** cualquier prueba de rechazo (`AE`/`AR`) dispara alarmas en el equipo **[Manual]**. Si se hace, que sea con el equipo fuera de servicio asistencial.

### 2.6 Aceptación

1. Reproducir el archivo crudo del 28/11 (`crudo_20261128_172.16.0.113.bin`) contra el middleware y comparar el resultado con la sección 2 de la base.
2. Sesión controlada con el equipo (§2.5).
3. Primeros días de uso: hoja del middleware y ticket del equipo en paralelo, comparando cada valor, antes de dejar de pegar tickets.

## 3. Registro de riesgos

| N.º | Riesgo | Prob. | Impacto | Mitigación | Estado |
|---|---|---|---|---|---|
| K1 | **Resultado asignado al protocolo equivocado** por un error de tipeo en "Pacient" que coincide con otro protocolo existente. El sistema no lo puede detectar si el número existe y las pruebas coinciden. | Media | Alto: un valor de otro paciente pasa al LIS | El bioquímico valida en el LIS; la hoja muestra `PID-5` completo en pantalla para comparar el texto extra con el paciente; señal de apellido en el cruce ([06](06-cruce-y-asignacion.md) §4). A futuro, código de barras (bidireccional) eliminaría el tipeo. | Abierto, inherente al tipeo manual (D18) |
| K2 | ACK `AA` a un mensaje que no se pudo interpretar: el equipo lo da por entregado. | Baja | Medio | Revisión visible en la barra de estado; los bytes se conservan y se reprocesan al corregir el parser. | Aceptado hasta probar `AE`/`AR` |
| K3 | La PC host es punto único de falla: si se apaga, no hay recepción ni web. | Media | Alto en el día | UPS, arranque automático del servicio, backup diario, procedimiento de vuelta a tickets manuales. | Abierto, P-D5 |
| K4 | Doble dilución: factor manual sobre valor ya diluido por el equipo. | Media | Alto | Aviso mientras P-D2 esté pendiente; bloqueo cuando se conozca el indicador ([06](06-cruce-y-asignacion.md) §6.3). | Abierto, P-D2 |
| K30 | **Dilución automática tomada como definitiva:** el equipo manda un solo valor ya diluido y sin marca, o un valor parcial antes del final, y se imprime como resultado normal. | Media hasta resolver P-D2 | Alto | El receptor guarda todo y no supone un resultado por prueba; varios resultados de la misma prueba van a revisión (D33); forzar una dilución en H14 es prioritario. | Abierto, P-D2 |
| K31 | Sin rangos de referencia, un valor muy alterado no se resalta en pantalla ni en la hoja. | Cierta | Bajo: el bioquímico valida en el LIS con sus rangos | Rangos configurables previstos para más adelante (P-D9). | Aceptado por ahora |
| K5 | El LIS cambia el diseño del protocolo. (Que fuera imagen escaneada quedó descartado: tiene texto nativo **[Hecho]**.) | Baja | Alto para la entrada de pedidos | Lectura por rótulos, no por posiciones fijas; rechazo estricto; carga manual de protocolo. | Mitigado |
| K6 | Sin identificación de operador, la auditoría no dice quién (D12). | Cierta | Medio | Campo `operador` previsto; opción de registrar el puesto. | Aceptado por decisión |
| K7 | Lectura de decimales con la configuración regional de Windows (×1.000.000). | Media si no se prueba | Alto | Cultura invariante y prueba específica (§2.1). | Cubierto por diseño (R24) |
| K8 | Redondeo o unidad distintos a los que espera el LIS. | Media | Medio | Mapeo editable; el valor transmitido completo siempre visible; confirmar P10 y P-D4. | Abierto |
| K9 | Retención corta impide rastrear un error detectado después. | Baja | Medio | Opción de conservar el diario crudo más tiempo ([03](03-modelo-de-datos.md) §6). | Decisión del usuario |
| K10 | La PC del BS-200E usa Windows 7, sin parches de seguridad. | Cierta | Medio | Subred de equipos aislada ([02](02-arquitectura-general.md) §5.2). Fuera del control del middleware. | Abierto |
| K11 | **Construir de más** por la meta de LIS completo: demoras sin beneficio en la versión 1. | Media | Medio | Interfaces sí, implementaciones alternativas no, hasta tener un caso real ([02](02-arquitectura-general.md) §1). | Vigilar |
| K12 | Proceso único: una falla en la web afecta la recepción. | Baja | Alto | Aislamiento interno; frontera en el diario para separar el receptor si hace falta ([02](02-arquitectura-general.md) §6). | Mitigado |
| K13 | Licencia de QuestPDF no aplicable a la organización. (.NET 10 LTS ya confirmado.) | Desconocida | Bajo: se cambia de biblioteca | Verificar la licencia antes del hito de la hoja; alternativa: otra biblioteca de PDF. | Abierto |
| K14 | Pruebas con el simulador actual darían falsa confianza (formato distinto). | Alta si se usa | Alto | R38: solo bytes reales. | Cubierto por diseño |
| K15 | Se cambia la configuración del equipo (códigos, unidades, decimales) y no se actualiza el mapeo. | Media | Medio | Un código de `OBX-3` sin mapeo va a "sin asignar" (no se pierde); unidad recibida distinta de la del mapeo genera aviso. | Cubierto por diseño |
| K17 | Los PDF se generan imprimiendo a "Microsoft Print To PDF" **[Hecho]**: si es un paso manual, alguien puede olvidarlo o tipear mal el nombre o la carpeta. | Depende de Q11 | Medio: los resultados quedan esperando protocolo | El nombre del archivo no se usa como dato; aviso de "esperando protocolo" con antigüedad; protocolo creado a mano. Si es manual, evaluar con el proveedor del LIS una salida automática. | Abierto, Q11 |
| K18 | Catálogo de prácticas incompleto o mal armado (paneles, ítems, códigos). | Media al inicio | Medio: determinaciones que no se cruzan o faltan en la hoja | Código desconocido genera aviso, no se descarta; los subítems impresos sirven de control. | Abierto, Q13 |
| K19 | Un valor calculado por el equipo (BI, LDL, no HDL, clearance) queda incoherente porque después se editó un operando en el middleware. | Media | Alto | La calculada pasa a revisión cuando se edita un operando; el middleware no recalcula (06 §6bis). | Cubierto por diseño |
| K20 | Variante de reactivo mal configurada como activa o inactiva, o código mal cargado en el mapeo (los códigos de variantes no siguen una regla fija **[Hecho]**). | Media | Bajo a medio: resultados en "sin asignar" | Cada código explícito en el mapeo ([09](09-mapeo-codigos-bs200e.md)); la variante deshabilitada o el código desconocido van a sin asignar. | Mitigado |
| K21 | Formato con coma mal aplicado (p. ej. separador de miles que convierte `1.015` en otra cosa). | Baja | Medio | Coma decimal sin separador de miles (D21); prueba específica de formato. | Cubierto por diseño |
| K22 | **Clearance con datos mal tipeados en el equipo** (diuresis o creatinina en sangre). El middleware recibe el resultado ya calculado. | Media | Alto | Mostrar la creatinina en sangre recibida al lado del clearance y avisar si difiere; ver si el equipo transmite los operandos (Q19). Es una dependencia del operador, fuera del control del middleware. | Abierto, Q19 |
| K23 | LDL calculada usada cuando no cumplía el criterio. | Media | Medio | Aviso y revisión cuando el criterio no se cumple; la directa preseleccionada si llegan las dos (06 §6bis). | Cubierto por diseño, Q18 |
| K28 | **Decimales en el front:** JavaScript representa los números como `double`; un valor de resultado convertido a número puede perder exactitud o cambiar al redondear. | Media si no se cuida | Alto | La API manda los valores como texto ya formateados (D21); el front no hace aritmética con resultados; el factor de dilución lo aplica el backend (D31, `CLAUDE.md`). | Cubierto por diseño |
| K29 | Contrato de API y front desalineados (un campo cambia en C# y el front no se entera). | Media | Medio | Tipos del front generados desde el contrato OpenAPI del repositorio; `npm run build` falla si no coinciden. | Cubierto por diseño |
| K16 | Sin la revisión de R22 (reemplazada por D24), dos pacientes con el mismo número tipeado se mezclan en un protocolo. | Media | Alto | Aviso cuando el apellido del texto extra no coincide con el PDF (06 §2). Si el operador no tipea apellido, el error no se detecta: queda la validación del bioquímico en el LIS. | Aceptado por decisión |
| K24 | Factor de dilución mal tipeado en "Pacient" (`DIL 1/50` en vez de `1/5`) o mal interpretado. | Media | Alto | El factor se propone y el operador lo confirma; hasta entonces, pendiente en la hoja (06 §6.2). | Mitigado |
| K25 | `167604/5` mal expandido o resultado asignado al protocolo equivocado de los dos. | Media | Alto | Sin asignación automática para varios protocolos; propuesta según qué pidió cada uno (06 §3). Alicuotar por protocolo lo evita. | Mitigado |
| K26 | La PC host no admite .NET 10 ni PostgreSQL actuales. | — | — | Windows 10 de 64 bits confirmado (Q20). | Cerrado |
| K27 | Códigos transcriptos de capturas con un error de lectura, o códigos de práctica "sin verificar" que no coinciden con el LIS (D28). | Baja a media | Medio: resultados en "sin asignar" | Verificar los códigos contra el equipo al cargarlos; cada práctica se marca verificada al aparecer en un protocolo real; un código sin mapeo nunca se pierde. | Abierto |
