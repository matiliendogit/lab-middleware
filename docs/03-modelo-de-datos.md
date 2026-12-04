# 03. Modelo de datos

Base: PostgreSQL (D3). Esquema conceptual: nombres y tipos orientativos, no son el script final.

## 1. Dos capas

| Capa | Contiene | Regla |
|---|---|---|
| **Inmutable** | Conexiones, mensajes crudos (bytes), resultados recibidos y controles tal como se parsearon, PDF recibidos y su extracción | Solo `INSERT`. Nadie la edita ni la borra desde la aplicación (R37). Solo la purga de retención borra. |
| **Interpretación** | Muestras agrupadas, protocolos virtuales, asignaciones, valores mostrados, factores de dilución, marcas, casos de revisión, configuración | Editable. Cada cambio se guarda como una versión nueva o un evento, nunca pisando el anterior. |

Los resultados recibidos se pueden **recalcular** desde los bytes del mensaje crudo. Por eso, si cambia el parser (por ejemplo, al resolver un pendiente), se puede reprocesar sin perder nada.

**Protección en la base, no solo en la aplicación:** el usuario de base del middleware no tiene permiso de `UPDATE` ni `DELETE` sobre las tablas inmutables; la purga corre con otro rol. Implementado en H5a con tres roles (§7): `lab_owner`, `lab_app` y `lab_purge`. La única excepción es el cierre de una conexión: `lab_app` puede cambiar solo `closed_at` y `close_reason` de `device_connection`.

## 2. Diagrama

```mermaid
erDiagram
  equipo ||--o{ conexion : abre
  conexion ||--o{ mensaje_crudo : trae
  mensaje_crudo ||--o| resultado_recibido : "se parsea en"
  mensaje_crudo ||--o| control_recibido : "se parsea en"
  equipo ||--o{ mapeo_prueba : tiene
  resultado_recibido }o--|| muestra_equipo : "se agrupa en"
  documento_pdf ||--o| protocolo : "origina"
  protocolo ||--o{ determinacion : pide
  determinacion ||--o{ asignacion : recibe
  resultado_recibido ||--o{ asignacion : "se asigna en"
  resultado_recibido ||--o{ valor_interpretado : "versiones de"
  caso_revision }o--o| resultado_recibido : sobre
  caso_revision }o--o| muestra_equipo : sobre
  caso_revision }o--o| documento_pdf : sobre
  evento_auditoria }o--|| protocolo : "puede referir"
```

## 3. Capa inmutable

### `equipo` (configuración, pero estable)

| Columna | Tipo | Nota |
|---|---|---|
| id | serial | — |
| nombre | text | "BS-200E" |
| adaptador | text | Qué adaptador lo atiende |
| activo | bool | — |

Es configuración y se edita, pero cada cambio va a `evento_auditoria`. **Desde H5a:** el puerto y las IP autorizadas (R1) no están en la tabla sino en appsettings (`Bs200e:ListenPort`, `Bs200e:AllowedAddresses`), porque dependen de la PC (D29). La migración carga el BS-200E con id 1.

### `conexion`

| Columna | Tipo | Nota |
|---|---|---|
| id | uuid | El id de conexión del diario (desde H5a; no lo genera la base) |
| equipo_id | int | — |
| ip_remota, puerto_remoto | inet, int | — |
| abierta_en | timestamptz (reloj host) | R3 |
| cerrada_en | timestamptz | Nulo mientras está abierta |
| motivo_cierre | text | R3: cierre remoto, reemplazada, error, apagado del servicio, sin cierre registrado (después de un corte del servicio) |

### `mensaje_crudo`

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| conexion_id | bigint | — |
| diario_archivo, diario_posicion | text, bigint | Clave de idempotencia con el diario, junto con el equipo (índice único). El archivo va sin carpeta (`2026-12-03.jsonl`): la ruta depende de la PC (D29) |
| recibido_en | timestamptz con ms (reloj host) | R28 |
| tipo_registro | text | `Message` o el tipo de pedazo (doc 04 §2.1). Agregado en H5a: los pedazos también se guardan |
| bytes | bytea | Exactos (R8). Tamaño observado ~300 bytes **[Hecho]** |
| sha256 | bytea | Detección de retransmisiones |
| tipo_mensaje | text | `MSH-9`, p. ej. `ORU^R01` |
| msh10 | text | Número de mensaje |
| msh7_texto | text | Hora del equipo, sin convertir (R28) |
| msh16 | text | 0 paciente, 2 control (R14) |
| ack_bytes | bytea | El ACK exacto enviado, nulo si no se respondió (R10). Sale del diario (doc 04 §2.2). **Decisión de MATI (03/12):** no hay `ack_enviado_en`; el ACK sale unos ms después de `recibido_en` |
| parseo_estado | text | ok / error / no aplica (pedazos) |
| parseo_error | text | — |

### `resultado_recibido` (paciente, `MSH-16` = 0)

Una fila por `OBX` (en el BS-200E, una por mensaje **[Hecho]**).

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| mensaje_id | bigint | — |
| equipo_id | int | — |
| pid5_texto | text | Completo (R19, R32) |
| protocolo_extraido | text | Dígitos iniciales; nulo si `PID-5` no empieza con número (R20) |
| protocolos_candidatos | text[] | Si `PID-5` trae varios protocolos (`167604/5` → 167604 y 167605) (D26). Un solo elemento en el caso normal |
| dilucion_texto | text | Sufijo de dilución tal como vino (`DIL 1/5`), nulo si no hay (D25) |
| factor_propuesto | numeric | Multiplicador leído del sufijo (5). Solo una **propuesta**: no se aplica hasta que el operador lo confirma |
| texto_extra | text | Lo que queda de `PID-5` sin protocolo ni dilución (apellido, iniciales, habitación) |
| obr2_texto | text | "Cód bar"; **[Pendiente]** P1 qué llega vacío |
| obr3_muestra | text | Nº de muestra del equipo |
| obr5_urgente | bool | R31 |
| obr7_texto | text | Hora de muestra, reloj equipo |
| obr15_tipo_muestra | text | — |
| obx2_tipo | text | `NM`/`ST` |
| obx3_codigo | text | — |
| obx4_nombre | text | Solo para mostrar **[Manual]** |
| obx5_texto | text | Tal como llegó (R23) |
| obx5_decimal | numeric | Conversión exacta, nula si no es número (R23, R24) |
| obx6_unidad, obx7_rango, obx8_marca, obx11_estado | text | — |
| obx13_texto, obx14_texto | text | "Resultado original" y hora **[Manual]** |
| dilucion_auto | text | sí / no / desconocido. **[Pendiente]** P-D2. "sí" cuando el mensaje traiga una marca de dilución o repetición del equipo; mientras P-D2 siga pendiente, "desconocido" (D33) |
| desfase_reloj_seg | numeric | `recibido_en` menos `MSH-7`, R28 |
| problemas_identificacion, problemas_parseo | text[] | Agregados en H5a: por qué la identificación (`PID-5`) o el resultado van a revisión (doc 04 §4.1 y §4.2). Los casos de revisión los abre H8 a partir de estas columnas |

### `control_recibido` (`MSH-16` = 2)

**Nunca se asigna a un protocolo** ni pasa por el cruce: no tiene relación con `asignacion` ni con `determinacion` (R15). Se guarda tal como llegó y se muestra aparte.

**Preparado para la fase futura de controles internos [Lab]:** la tabla guarda prueba, nombre del control, lote, vencimiento, nivel, media, DE, resultado, unidad y hora. Con eso, más adelante se pueden agregar tablas propias (material de control, lote, nivel, valores objetivo, reglas de aceptación y gráficos) que lean de `control_recibido` sin cambiarla. No se construye nada de eso en la versión 1. El código de prueba de los controles (`OBR-2`) puede no coincidir con el "Cód en LIS" (ALB 86 contra 015, [09](09-mapeo-codigos-bs200e.md) §3.1), así que se guarda como texto propio y no se cruza con el mapeo de pacientes.

Columnas según la tabla de la sección 7 de la base (`OBR-2` código, `OBR-3` nombre, `OBR-13` control, `OBR-14` lote, `OBR-17` nivel, `OBR-18` media, `OBR-19` DE, `OBR-20` resultado, `OBR-21` unidad). Tabla separada para que nunca se mezcle con pacientes (R15).

### `documento_pdf`

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| ruta_original | text | En la carpeta compartida |
| sha256 | bytea | Idempotencia (D17) |
| tamano, modificado_en | bigint, timestamptz | Del sistema de archivos |
| detectado_en | timestamptz | — |
| copia | bytea o ruta local | Copia del archivo tal como se leyó |
| extraccion | jsonb | Campos crudos extraídos, con sus coordenadas |
| estado | text | aceptado / rechazado / en revisión |
| motivo_rechazo | text | — |

**Implementado en H7b (03/12)** como `pdf_document`:
- **Columnas:** `file_name`, `original_path`, `sha256` (único), `size_bytes`, `modified_at`, `detected_at`, `copy_path`, `status`, `rejection_reasons`, `rejection_detail`, `warnings`, `protocol_number` y `order_json`.
- **Copia:** `copy_path` es la ruta relativa en la carpeta local de copias (decisión de MATI). La purga de H12 tiene que borrar también esos archivos.
- **Estado:** `Accepted` o `Rejected`. "En revisión" lo decide H8, que abre los casos.
- **Rechazo:** `rejection_reasons` y `warnings` son `text[]` con los nombres de doc 05 §4.
- **Extracción:** `extraccion` quedó como `order_json` (`jsonb`), con el pedido normalizado sin coordenadas, y sin DNI ni saldo. `protocol_number` está aparte para que el cruce lo busque.
- **Permisos:** `lab_app` lee e inserta; `lab_purge` lee y borra.

## 4. Capa de interpretación

### `mapeo_prueba` (R27)

| Columna | Tipo | Nota |
|---|---|---|
| id | serial | — |
| equipo_id | int | — |
| codigo_equipo | text | `OBX-3`, p. ej. 412 |
| variante | text | Marca del reactivo, **libre**: `biotecnica` (por defecto), `wiener`, `gt_lab`… (D22). Cada variante es una fila con su propio `codigo_equipo` (p. ej. 902 y 9021). Lista real en [09](09-mapeo-codigos-bs200e.md) |
| tipo_prueba | text | medida / calculada por el equipo / dato tipeado en el equipo (Diuresis, Crea Suero) |
| codigo_lis_verificado | bool | Falso si la práctica del LIS se cargó por la regla general (D28) y todavía no apareció en un protocolo real |
| activa | bool | Se habilita o deshabilita según el stock (D22). Varias filas pueden apuntar a la misma determinación; normalmente una sola activa |
| nombre_equipo | text | GLU |
| codigo_lis, nombre_lis | text | **[Pendiente]** P-D4 |
| unidad_mostrar | text | Hoy, la del equipo; **[Pendiente]** si el LIS usa otra |
| factor_conversion_unidad | numeric | 1 por defecto. Solo si el LIS usa otra unidad |
| decimales | int | R25 |
| metodo_redondeo | text | **[Pendiente]** P10; por defecto medio hacia arriba, marcado como provisorio |
| se_transmite | bool | Falso para una prueba sin código LIS en el equipo. Hoy ninguna de la lista ([09](09-mapeo-codigos-bs200e.md)) |
| orden_en_hoja | int | — |

**Rangos de referencia (P-D9, fase futura):** hoy no se definen y el equipo no los manda. Cuando se definan, se agregan al mapeo (o a una tabla `rango_referencia` por determinación, sexo y edad si hiciera falta) **sin tocar la capa inmutable**: el "fuera de rango" sería una marca calculada en la interpretación, distinta de lo que mande el equipo en `OBX-8`. No se implementa en la versión 1. [Propuesta]

Lista completa de los 46 códigos del equipo en [09](09-mapeo-codigos-bs200e.md) **[Hecho]**. El 86 de albúmina vino de un control, no de un paciente (09 §3.1).

**Implementado en H6 (03/12)** como `test_mapping`, con solo las columnas de identificación (decisión de MATI): `test_code`, `test_name`, `variant`, `kind`, `practice_code`, `panel_item`, `is_verified` e `is_active`. Diferencias con esta tabla:
- **El mapeo apunta a la determinación:** a la práctica, y al ítem si es un panel. Así varias variantes van a la misma determinación. Reemplaza a `practica_item.mapeo_prueba_id`, que con variantes tendría que apuntar a varias pruebas.
- **Columnas que llegan después:** `unidad_mostrar`, `factor_conversion_unidad`, `decimales` y `metodo_redondeo` en H10, cuando se formatean los valores. `se_transmite` y `orden_en_hoja` no se crean: hoy todas las pruebas se transmiten, y el orden de la hoja es el del PDF ([07](07-interfaz-y-salida.md) §3.3).
- **El equipo** va por `device_id`; su puerto y sus IP están en appsettings (D29).

### `practica_lis` y `practica_item` (catálogo)

Agregado el 30/11 al ver que el protocolo trae **paneles** y prácticas administrativas ([05](05-entrada-de-protocolos-pdf.md) §5).

| `practica_lis` | Tipo | Nota |
|---|---|---|
| codigo | text | Clave. Texto, no número |
| nombre | text | — |
| tipo | text | simple / panel / administrativa |
| activo | bool | — |

| `practica_item` | Tipo | Nota |
|---|---|---|
| practica_codigo | text | — |
| orden | int | — |
| nombre_item | text | Como figura en el PDF (`GOT`, `BIL T`; en el catálogo se usa el nombre del equipo, `BT`) |
| codigo_lis_item | text | Si existe. Los códigos del equipo de cada ítem están en [09](09-mapeo-codigos-bs200e.md) (GOT 873, BT 1101, etc. **[Hecho]**) |
| mapeo_prueba_id | int | Prueba del equipo que la produce; nulo si ninguna |
| calculada | bool | BI, colesterol no HDL, LDL calculada, clearance, Ca corregido, Ca iónico. **Las calcula el equipo** (D23) |
| operandos | text[] | Ítems de los que depende el cálculo (p. ej. BI ← BT, BD). No es una fórmula: el middleware no calcula. Sirve para avisar si un operando se edita después (06 §6bis) |
| regla_validez | text | Condición informativa del laboratorio (LDL calculada: TG < 150 y 70 < LDL < 120, límites excluidos, como en [06](06-cruce-y-asignacion.md) §6bis y Q18; Ca corregido: albúmina < 4) **[Lab]**. Se evalúa solo para **mostrar un aviso**, nunca para ocultar o reemplazar un valor |

Una práctica simple tiene un solo ítem. Una administrativa, ninguno. Un código del PDF que no está en el catálogo se guarda igual y genera aviso.

**Implementado en H6 (03/12)** como `lis_practice` (`code`, `name`, `kind`, `active`) y `lis_practice_item` (`practice_code`, `name`, `item_order`). Por ahora `lis_practice_item` guarda solo los ítems de los paneles: una práctica simple es su propia determinación, así que no tiene fila de ítem. `codigo_lis_item` no se crea porque no se conoce ninguno. `calculada` ya está en el mapeo como el tipo de la prueba. `operandos` y `regla_validez` llegan en H8 o H9, cuando se usen.

### `muestra_equipo`

Agrupa resultados por (`equipo`, `OBR-3`, `OBR-7`, `PID-5`) según R21.

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| equipo_id, obr3, obr7_texto, pid5_texto | — | Clave de agrupación |
| protocolo_extraido | text | — |
| jornada | date | Jornada (7:00 a 7:00) del primer resultado. Informativa (R22 fue reemplazado por D24) |
| jornada_ultima_actividad | date | Para la retención (§6) |
| estado | text | agrupada / en revisión |

### `protocolo` y `determinacion`

| `protocolo` | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| numero_original | text | Tal como vino en el PDF |
| numero_vigente | text | Editable (D6); el original no se pierde |
| fecha | date | Del PDF; ver Q2 sobre unicidad |
| hora_texto | text | `HORA:` del PDF, p. ej. `7:53AM` **[Hecho]**; sin convertir |
| paciente_original | jsonb | Datos tal como vinieron: nombre, edad, médico, obra social. **No** se guardan DNI ni saldo (Q7; decisión de MATI del 03/12: nunca, el lector de PDF ni los extrae) |
| paciente_vigente | jsonb | Editables |
| observacion | text | Renglón libre del PDF ("UTI C5"). Se muestra, no se interpreta |
| documento_pdf_id | bigint | Nulo si se crea a mano |
| origen | text | pdf / manual / (futuro) hl7, api |
| estado | text | abierto / impreso / cerrado |

| `determinacion` | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| protocolo_id | bigint | — |
| practica_codigo | text | Código de práctica del PDF (p. ej. `481`), como texto: hay ceros a la izquierda (`001`, `05`) **[Hecho]** |
| codigo_lis, nombre_lis | text | De la determinación; igual a la práctica si es simple, o del subítem del panel |
| orden | int | Orden del PDF y, dentro del panel, del catálogo |
| mapeo_prueba_id | int | Nulo si el BS-200E no la hace |
| estado | text | pendiente / recibida / no la hace este equipo / sin código (manual) / en revisión |

### `asignacion`

Vincula un resultado recibido con una determinación. Una asignación nunca se edita: para cambiarla se crea otra y la anterior queda `vigente = false`.

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| resultado_id | bigint | — |
| determinacion_id | bigint | — |
| origen | text | automática / manual |
| regla | text | Qué regla del cruce la produjo (para explicar por qué) |
| vigente | bool | Una sola vigente por resultado (índice único parcial) |
| elegido | bool | Si hay varios resultados para la misma determinación (repetición, R18), cuál va a la hoja |
| creado_en | timestamptz | — |
| operador | text, **opcional** | D12 |

### `valor_interpretado`

Versiones del valor que se muestra para un resultado. Si no hay ninguna, se muestra el recibido con el redondeo del mapeo.

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| resultado_id | bigint | — |
| version | int | 1, 2, 3… |
| factor_dilucion | numeric | Nulo si no hay dilución manual (D8) |
| valor_manual_texto | text | Solo para motivo "corrección" o resultados de texto |
| valor_calculado | numeric | `obx5_decimal × factor` o el manual; calculado por el sistema |
| motivo_codigo | text | De `motivo_edicion` |
| nota | text | Libre, opcional |
| vigente | bool | — |
| creado_en | timestamptz | — |
| operador | text, **opcional** | D12 |

Regla: si hay `factor_dilucion`, el valor se **calcula**; no se acepta un número tipeado a la vez (D8).

### `motivo_edicion`

Lista extensible: `dilucion_manual`, `correccion`, `dudoso`, `repeticion`, `carga_manual` (p. ej. diuresis, D23). Cada motivo indica si cambia el valor o solo marca. Todos producen la misma marca en la hoja (D9).

### `caso_revision`

| Columna | Tipo | Nota |
|---|---|---|
| id | bigserial | — |
| tipo | text | sin_protocolo (R20), apellido_no_coincide (D24), varios_protocolos (D26), dilucion_a_confirmar (D25), grupo_inconsistente (R21), duplicado (R18), retransmision_probable, sin_asignar, pdf_rechazado, mensaje_no_interpretable |
| referencias | — | resultado, muestra, documento, según el tipo |
| sugerencias | jsonb | Candidatos con puntaje y motivo ([06](06-cruce-y-asignacion.md)) |
| estado | text | abierto / resuelto / descartado |
| resolucion | text | Qué se decidió |
| creado_en, resuelto_en | timestamptz | — |
| operador | text, **opcional** | D12 |

## 5. Auditoría

`evento_auditoria` es de solo agregado: cada acción que modifica la interpretación o la configuración deja un evento con: momento, tipo de acción, entidad, valor anterior, valor nuevo, origen (sistema/operador) y `operador` **opcional**.

**Sobre D12 (sin identificar operador).** Con esta decisión, la auditoría responde *qué* y *cuándo*, no *quién*. R37 de la base pide "con quién y cuándo": la decisión del usuario prevalece, y se registra la diferencia. Para agregarlo después:

1. La columna `operador` ya existe en todas las tablas que registran acciones humanas y hoy queda nula.
2. Agregar identificación es un cambio en la web y la API (pedir nombre al abrir el puesto, o usuario y clave), no en el esquema.
3. No hace falta migrar datos: los eventos anteriores quedan con operador nulo, que es la verdad.

Se propone, sin imponerlo, registrar al menos **desde qué puesto** (IP del navegador) se hizo cada acción. No agrega pasos al operador y acota el "quién" a una PC. [Propuesta]

## 6. Retención (D20)

### Jornada

Una **jornada** va de las 7:00 de un día a las 7:00 del siguiente, en hora local de la PC host **[Lab]**. La hora de inicio es configuración (D29). Ejemplo: algo que llega el 1/12 a las 6:50 pertenece a la jornada del 30/11; algo que llega a las 7:05, a la del 1/12.

Cada protocolo, muestra del equipo y resultado tiene su **jornada de última actividad**: la jornada en la que llegó, se asignó, se editó o se imprimió por última vez. Así, un protocolo que se sigue trabajando no envejece.

### Regla de purga [Propuesta]

**A las 7:00 del día D se purga todo lo cuya última actividad sea de la jornada D-2 o anterior.**

| Llegó | Jornada | Se purga | Tiempo conservado |
|---|---|---|---|
| 30/11 07:05 | 30/11 | 2/12 07:00 | 48 h |
| 1/12 06:50 | 30/11 | 2/12 07:00 | 24 h 10 min |
| 1/12 07:05 | 1/12 | 3/12 07:00 | 48 h |

Todo se conserva **al menos 24 h después de cerrada su jornada**, y como máximo 48 h. Lo que llega a las 6:50 no se pierde a los 10 minutos: sigue disponible durante toda la jornada siguiente.

| Aspecto | Regla |
|---|---|
| Cuándo corre | A la hora de inicio de jornada. Si la PC estuvo apagada, al arrancar el servicio se ejecuta la purga pendiente. |
| Qué no se purga nunca automáticamente | Lo que esté en "sin asignar", en revisión abierta o "esperando protocolo". Se avisa en pantalla que superó la retención y el operador decide (descartar o seguir). |
| Qué se purga | Capa de interpretación y capa inmutable del mismo conjunto, juntos, para no dejar referencias rotas. Diario y copias de PDF de esas jornadas también. |
| Cómo | Tarea con un rol de base distinto del de la aplicación. Cada purga deja un evento técnico (cuántas filas, de qué jornadas), sin datos de pacientes. |
| Pantallas | Por defecto muestran la jornada actual y la anterior. |
| Controles de calidad | Misma regla por ahora. Cuando llegue la fase de controles internos, probablemente necesiten más retención (es su razón de ser). |

**Observación crítica.** Una retención corta reduce el riesgo de privacidad, pero hace que un error detectado al día siguiente en el LIS ya no se pueda rastrear hasta los bytes del equipo. Si eso importa, conviene conservar el diario crudo (que pesa poco: ~300 bytes por resultado **[Hecho]**) más tiempo que la interpretación. Es decisión del usuario. **Decisión de MATI (03/12, H12):** el diario se purga con la misma regla que el resto.

### Implementación (H12, 03/12)

- **Dónde:** `Workday` (dominio) calcula la jornada y el límite; `RetentionPurge` y `PurgeSelector` (`Persistence`) deciden y borran con el rol `lab_purge` (`ConnectionStrings:LabMiddlewarePurge`); `RetentionService` (Host) la corre al arrancar y a cada `Retention:WorkdayStart` (appsettings, "07:00"). Repetirla no cambia nada, así que no guarda cuándo corrió la última.
- **Última actividad, calculada al purgar** con las fechas que ya existen (no hay columnas `jornada_ultima_actividad`): creación y cambio de número del protocolo, asignaciones, llegada y versiones de sus resultados, reimpresiones del PDF, impresiones de la hoja y casos abiertos o cerrados sobre él.
- **"Resuelto":** un resultado con asignación vigente o con un caso cerrado (por ejemplo, descartado). Lo demás (esperando protocolo, sin asignar, en revisión) nunca se borra y se cuenta en la barra de estado como "sin resolver de jornadas anteriores".
- **Dos salvaguardas por cómo funciona la carga:**
  - Al arrancar, la ingesta vuelve a cargar lo que está en el diario y no en la base (doc 02 §4). Por eso un mensaje se borra solo si se puede borrar **todo su archivo del diario** (uno por día), y el archivo se borra antes que las filas.
  - El sondeo vuelve a tomar los PDF modificados en las últimas `MaxFileAgeHours`. Un PDF, y su protocolo, se borran solo cuando ya salieron de esa ventana.
- **Orden de borrado** (sin cascadas): casos cerrados, impresiones, asignaciones, versiones, vínculos de muestras, documentos del protocolo, determinaciones, protocolos, muestras, resultados, controles, mensajes, conexiones, PDF y auditoría (salvo la del mapeo, que es configuración). Todo en una transacción.
- **Registro:** cada corrida deja una línea con las filas borradas por tabla, los archivos y los vencidos sin resolver, sin datos de pacientes.

## 7. Implementación (desde H5a)

**Decisiones de MATI (03/12):** EF Core con Npgsql; las migraciones se aplican en un paso aparte con el rol dueño, nunca desde el servicio; en H5 solo se crea la capa inmutable, y cada tabla de la interpretación llega con el hito que la usa (mapeo y catálogo en H6, PDF en H7, muestras, protocolos, asignaciones y revisión en H8, ediciones y auditoría en H9).

Los nombres de este documento son conceptuales; en la base van en inglés y en snake_case (CLAUDE.md):

| Doc 03 | Tabla | Código (`LabMiddleware.Persistence/Entities`) |
|---|---|---|
| `equipo` | `device` | `Device` |
| `conexion` | `device_connection` | `DeviceConnection` |
| `mensaje_crudo` | `raw_message` | `RawMessage` |
| `resultado_recibido` | `received_result` | `ReceivedResult` |
| `control_recibido` | `received_quality_control` | `ReceivedQualityControl` |
| `practica_lis` (H6) | `lis_practice` | `LisPractice` |
| `practica_item` (H6) | `lis_practice_item` | `LisPracticeItem` |
| `mapeo_prueba` (H6) | `test_mapping` | `TestMapping` |
| `documento_pdf` (H7b) | `pdf_document` | `PdfDocument` |
| `protocolo` (H8a) | `protocol` | `Protocol` |
| `determinacion` (H8a) | `protocol_determination` | `ProtocolDetermination` |
| (nueva, H8a) | `protocol_document` | `ProtocolDocument` |
| `caso_revision` (H8a) | `review_case` | `ReviewCase` |

**Protocolos (H8a, 03/12).**
- **`protocol`:** se crea desde el PDF aceptado. El número es único (D27). El paciente va en `patient_json`, sin DNI ni saldo. El número vigente y las ediciones llegan en H9.
- **`protocol_document`:** reemplaza a `protocolo.documento_pdf_id`. Registra cada PDF de un protocolo y con qué relación: lo creó (`Created`), es otra impresión igual (`SameContent`) o es una impresión con cambios (`ChangedContent`). Así se conservan las reimpresiones.
- **`protocol_determination.state`:** `Pending`, `Received`, `InReview`, `NotDoneByThisDevice` o `UnknownPractice`. "Sin código (manual)" no se crea, porque hoy todas las pruebas tienen código.
- **`review_case`:**
  - tiene un `subject_key` (tipo y referencias) con índice único mientras el caso está abierto, así que volver a procesar no abre dos veces el mismo caso;
  - estados: `Open`, `Resolved`, `Discarded` y `Superseded` (lo cierra el sistema cuando cambió la causa, H8b);
  - en H8a referencia protocolo y PDF; los resultados, las muestras y la propuesta se suman en H8b (abajo).
- **Permisos de estas tablas:** `lab_app` lee, inserta y modifica, pero no borra; `lab_purge` lee y borra.

**Impresiones (H11, 03/12).**
- **`protocol_print`** (`ProtocolPrint`, tabla nueva): una fila por impresión de la hoja con `protocol_id`, `version` (1, 2, 3…, única con el protocolo), `fingerprint` (resumen SHA-256 del contenido impreso), `printed_at` y `workstation`. El PDF no se guarda: se regenera (doc 07 §3.2).
- **Permisos:** de solo agregado. `lab_app` lee e inserta; `lab_purge` lee y borra.

**Muestras y asignaciones (H8b, 03/12).**

| Doc 03 | Tabla | Qué cambia |
|---|---|---|
| `muestra_equipo` | `device_sample` | Clave única de R21: equipo, `OBR-3`, `OBR-7` y `PID-5`. `protocolo_extraido`, `jornada` y `jornada_ultima_actividad` no se crean: el protocolo está en cada resultado y la jornada llega en H12 |
| (nueva) | `sample_result` | En qué muestra está cada resultado. Así `resultado_recibido` sigue siendo inmutable |
| `asignacion` | `result_assignment` | Índice único parcial: una sola asignación vigente por resultado. `elegido` y `operador` llegan en H9 |

`review_case` suma referencias a resultado, muestra, mensaje y determinación, y la propuesta (`proposal_json`). Sus tipos se nombran en inglés (doc 06 §0); por ejemplo, `sin_asignar` se divide según la causa: `ProtocolNotFound`, `SeveralProtocols`, `TestNotRequested`…

**H8c (03/12) no cambia tablas.** Los tipos nuevos (`SurnameMismatch`, `LdlCriteriaNotMet`, `CorrectedCalciumNotApplicable`, `CalculatedCriteriaUnverifiable`) son texto en `review_case.type`, y las sugerencias de protocolo (`sugerencias` de este doc) van dentro de `proposal_json`, cada una con sus motivos.

**Ediciones y auditoría (H9a, 03/12).**

| Doc 03 | Tabla o columna | Qué cambia |
|---|---|---|
| `valor_interpretado` | `result_value_version` | Cada versión guarda el estado completo: factor, valor manual (texto y número), dudoso, motivo, nota, operador y puesto, más el valor que quedó (`displayed_value`, sin redondear). No tiene `vigente`: la vigente es la de número más alto, así la tabla es de solo agregado. Índice único por resultado y número de versión |
| `evento_auditoria` | `audit_event` | Antes y después en `jsonb`, origen, operador y puesto opcionales. Solo agregado |
| `asignacion.elegido` | `protocol_determination.chosen_result_id` | El elegido es uno por determinación, así que va en la determinación |
| `caso_revision.resolucion` | `review_case`: `resolution`, `closed_by` (`System` u `Operator`) y `operator` | — |
| `motivo_edicion` | Lista fija en el código (`EditReason`) | Cada motivo tiene su comportamiento propio. Si la web (H10) necesita motivos editables que solo marquen, se agrega la tabla ahí |

- **Versión para la concurrencia:** `protocol_determination` y `review_case` usan `xmin` de PostgreSQL, que no suma columnas y cambia con cada `UPDATE`.
- **Permisos:** `lab_app` lee e inserta en `result_value_version` y `audit_event`, pero no puede modificar ni borrar. `lab_purge` lee y borra.

**Protocolos manuales y edición (H9b, 03/12).**
- **`protocol`** suma:
  - `original_number` (`numero_original`); `number` es el vigente;
  - `origin` (`Pdf` o `Manual`);
  - `number_set_at`: desde cuándo tiene el número vigente, para volver a evaluar los "protocolo no encontrado";
  - su versión en `xmin`.
- **No se agrega `paciente_original`:** el de un PDF queda en `pdf_document.order_json`, y el de un protocolo manual, en su evento de creación en `audit_event`.
- **`review_case.status = Discarded`:** lo que el operador descartó no se vuelve a cruzar.

**Decimales del mapeo (H10a, 03/12).**
- **`test_mapping.decimals`** (nulo) sale de los informes del LIS (doc 05 §8): GLU, UREA, CREA y bilirrubinas con 2; GOT, GPT, FAL, COL, TG y GGT con 0, con sus variantes.
- **Sin dato:** el valor se muestra como lo manda el equipo, sin ceros de más (decisión de MATI).
- **Permisos:** `lab_app` puede cambiar solo `is_active` y `decimals` (permiso por columna), con un evento `UpdateMapping` en la auditoría.

**El estado de un resultado no se guarda: sale de los datos.**
- **Asignado:** tiene una asignación vigente.
- **Sin asignar o en revisión:** tiene un caso abierto, propio o de su muestra.
- **Esperando protocolo:** ninguna de las dos cosas.

El catálogo y el mapeo los carga la migración `AddTestCatalog` desde `Seed/bs200e-catalog.json` ([09](09-mapeo-codigos-bs200e.md) §4). Por ahora `lab_app` solo puede leerlos; editarlos desde la web, con auditoría, llega en H10. `lab_purge` no los toca, porque son configuración.

Las columnas siguen el mismo criterio (`recibido_en` → `received_at`, `msh10` → `message_control_id`, `msh7_texto` → `device_time_text`, `msh16` → `result_type`, `obx3_codigo` → `test_code`). Ninguna clave foránea borra en cascada: la purga (H12) borra cada tabla a propósito.

**Roles** (los crea `tools/deploy/New-LabDatabase.ps1`; los permisos los da la migración):

| Rol | Permisos |
|---|---|
| `lab_owner` | Dueño de la base y de las tablas; aplica las migraciones |
| `lab_app` (el servicio) | `SELECT` en `device`; `SELECT` e `INSERT` en las cuatro tablas inmutables; `UPDATE` solo de `closed_at` y `close_reason` de `device_connection` |
| `lab_purge` | `SELECT` y `DELETE` en las cuatro tablas inmutables |

Las pruebas de `LabMiddleware.Persistence.Tests` verifican que `lab_app` no puede editar, borrar ni cambiar el esquema.
