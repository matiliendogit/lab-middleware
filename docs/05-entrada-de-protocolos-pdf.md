# 05. Entrada de protocolos (PDF)

Versión 2, 30/11/2026. Actualizada con los PDF de ejemplo que mandó el laboratorio ese día: dos protocolos de trabajo (`P 167662 GIMENEZ.pdf` y `P 167541 LEZANO.pdf`) y los dos informes finales validados por el LIS. **Los datos son ficticios** **[Lab]**. Lo que figura como **[Hecho]** en este documento se observó en esos 4 archivos, así que la muestra es chica: dos protocolos.

## 1. Qué se sabe

| Afirmación | Origen |
|---|---|
| El LIS genera un PDF por protocolo, en una carpeta compartida. Todos los protocolos generan PDF. | [Decisión] |
| Un paciente puede tener varios protocolos, cada uno con su PDF. | [Decisión] |
| El PDF puede aparecer antes o después de que la muestra pase por el equipo. | [Decisión] |
| **El PDF tiene texto nativo**, con fuentes incrustadas y mapeo Unicode. La extracción da texto limpio, sin necesidad de OCR. | **[Hecho]** (antes era [Supuesto]) |
| El PDF lo produce **"Microsoft: Print To PDF"**, con título de documento `JOB_CWDEFAULT`. Es decir, el LIS **imprime** el protocolo en la impresora virtual de Windows; no lo exporta. | **[Hecho]** (metadatos de los dos archivos) |
| Una página A4. Todo el contenido ocupa la franja superior izquierda (unos 330 × 450 pt), como si fuera un formato de ticket impreso en A4. | **[Hecho]** |
| Los PDF siempre llegan con permiso de lectura para la cuenta del middleware. | **[Lab]** (03/12) |
| La carpeta se renueva todos los días: nunca acumula PDF de más de uno o dos días. | **[Lab]** (03/12) |
| Los PDF de protocolos a procesar se pueden nombrar `P número.pdf` (la P, un espacio y solo el número, por ejemplo `P 167541.pdf`), sin el apellido. | **[Lab]** (03/12), a aplicar en el LIS |

**Consecuencia de "Print To PDF" (confirmada el 30/11).** Cada PDF lo genera a mano un administrativo, técnico o bioquímico, y **el nombre del archivo es libre**, aunque suele seguir el patrón `P número APELLIDO` **[Lab]**. Por eso el diseño **no usa el nombre del archivo** como dato: la identificación sale solo del contenido. El nombre se compara con el contenido únicamente para dar un aviso. Un protocolo que nadie imprime no llega nunca al middleware (K17).

**Actualizado el 03/12:** el laboratorio puede fijar el nombre `P número.pdf` [Lab]. Igual se sigue sin usar el nombre como dato y se leen todos los `*.pdf`: un archivo mal nombrado se procesa igual y solo genera el aviso, en vez de perderse. Con ese nombre, además, el archivo ya no trae datos del paciente.

## 2. Formato observado del protocolo de trabajo

### 2.1 Estructura

```
ANALISIS N0:   167662            EDAD: 63  HORA: 7:53AM
PACIENTE:  GIMENEZ NORA DELIA          MEDICO:  LAROSE JOHNSON
OBRA SOCIAL:  SEMPRE              FECHA:  30/11/2026
DNI:   ########                   SALDO PESOS:   0.00
UTI C5                                   ← renglón libre (ubicación u observación)
-------------------------------------------------
475- HEMOGRAMA
-------------------------------------------------
412- GLUCOSA
-------------------------------------------------
546- IONOGRAMA
Na:                                      ← subítems sin código
K:
-------------------------------------------------
...
```

(El DNI se ocultó en este documento. Los demás datos son los ficticios del ejemplo.)

### 2.2 Encabezado

Cuatro renglones con rótulo y valor, en dos columnas, más un renglón libre **[Hecho]**:

| Rótulo | Ejemplo | Uso propuesto |
|---|---|---|
| `ANALISIS N0:` | `167662`, `167541` | **Número de protocolo.** 6 dígitos en los ejemplos. El rótulo dice literalmente "N0" (cero), no "Nº". |
| `EDAD:` | `63` | Mostrar. No hay campo de sexo. |
| `HORA:` | `7:53AM` | Hora en formato de 12 horas con AM/PM. Guardar como texto. **[Pendiente]** qué hora es (alta del protocolo, extracción, impresión). |
| `PACIENTE:` | `GIMENEZ NORA DELIA` | Apellido y nombres en mayúsculas, sin coma separadora. Mostrar y usar como señal en las sugerencias del cruce ([06](06-cruce-y-asignacion.md) §4). |
| `MEDICO:` | `LAROSE JOHNSON` | Mostrar si se decide (Q7). |
| `OBRA SOCIAL:` | `SEMPRE`, `I.N.S.S.J.P.(AMBULAT` | Aparece **truncada** a 20 caracteres en el segundo ejemplo. No se usa. |
| `FECHA:` | `30/11/2026`, `26/11/2026` | Fecha del protocolo, día/mes/año. Se acepta con o sin cero adelante (`1/12/2026` o `01/12/2026`), porque la hora del mismo encabezado viene sin cero (`7:23AM`) y no se vio ningún ejemplo de los días 1 a 9. En el ejemplo de LEZANO es 26/11 y el PDF se generó el 30/11 **[Hecho]**: la fecha del protocolo **no** es necesariamente el día en que se procesa la muestra. |
| `DNI:` | 7 u 8 dígitos | **[Propuesta]** No guardarlo salvo que el laboratorio lo pida (Q7): no hace falta para el cruce y es un dato personal. |
| `SALDO PESOS:` | `0.00` | Dato de facturación. **No se guarda.** |
| Renglón libre (sin rótulo), entre `DNI` y el primer separador | `UTI C5`, `MARTES/ TOMA SERVAL, COLESTEROL Y PROSTATA` | Ubicación u observación. Se guarda como texto y se muestra. **No** se interpreta: el segundo ejemplo nombra estudios (COLESTEROL, PROSTATA) que no deben tomarse como pedidos. **[Pendiente]** si puede ocupar más de un renglón o faltar. |

**Las posiciones horizontales cambian entre archivos [Hecho].** `MEDICO:` empieza en x = 213 pt en un ejemplo y en x = 222 pt en el otro; `FECHA:` en 194 y 212. La columna derecha se corre según el largo del texto de la izquierda: el LIS arma cada renglón como texto con espacios, no en columnas fijas. Por eso **las coordenadas fijas no sirven para la columna derecha** (ver §4).

Lo que sí es estable en los dos ejemplos **[Hecho]**: el margen izquierdo (x ≈ 34 a 36 pt), la altura de cada renglón del encabezado (y = 15,0; 40,5; 65,9; 91,4 pt) y el paso de 13,4 pt entre renglones de la lista.

### 2.3 Lista de estudios

Cada estudio es un renglón `CÓDIGO- NOMBRE`, separado del siguiente por un renglón de 49 guiones **[Hecho]**.

| Observación | Ejemplos | Consecuencia |
|---|---|---|
| El código es numérico y de largo variable, a veces con ceros a la izquierda | `05-`, `001-`, `412-`, `1001-`, `1070-` | **Guardar el código como texto**, tal cual. `001` y `1` pueden no ser lo mismo. |
| Hay ítems que **no son determinaciones** sino prácticas administrativas | `001- ACTO BIOQUIMICO`, `1001- ACTO BIOQUIMICO INTERNADO` | Se marcan en el catálogo como "administrativa" y no aparecen en la hoja. |
| Hay **paneles**: un código que agrupa varias determinaciones, con renglones de subítems **sin código** debajo | `481- HEPATOGRAMA` con `GOT:`, `GPT:`, `FAL:`, `BIL T:`, `BIL D:`, `BIL I:`; `546- IONOGRAMA` con `Na:`, `K:` | El panel se expande en sus determinaciones según un **catálogo** del laboratorio, no según el texto de los subítems (ver §5). |
| Los subítems pueden ir en dos columnas | `GOT:` y `BIL T:` en el mismo renglón | Los subítems se leen solo para validar contra el catálogo. |
| Hay paneles sin subítems impresos | `475- HEMOGRAMA`, `05- ACIDO BASE NORMOGRAMA`, `711- ORINA COMPLETA` | Igual se expanden por catálogo (fuera de alcance del BS-200E). |
| El orden de la lista coincide con el orden del informe final del LIS | Hemograma, glucemia, urea, creatinina, iono, gases, lactato, cloro | Se usa para ordenar la hoja ([07](07-interfaz-y-salida.md) §3.3). |

**El código del LIS coincide con el código del equipo, al menos para la glucosa [Hecho].** `412- GLUCOSA` en el protocolo y `OBX-3` = `412` para GLU en los mensajes del BS-200E (base, anexo A). Es consistente con que el campo del equipo se llama "Cód en LIS". **Confirmado (30/11) con la lista del equipo** para las 7 prácticas de los ejemplos que hace el BS-200E: 412, 902, 192, 420, 174, 876 y 592 **[Hecho]**. Los ítems de paneles (GOT 873, BT 1101…) y las variantes de reactivo tienen códigos propios ([09](09-mapeo-codigos-bs200e.md)).

### 2.4 Qué pide cada protocolo de ejemplo y qué haría el BS-200E

Clasificación actualizada el 30/11 con la lista de pruebas del equipo ([09](09-mapeo-codigos-bs200e.md)):

| Protocolo | Código | Estudio | ¿Lo hace el BS-200E? |
|---|---|---|---|
| ambos | 412 | Glucosa | Sí **[Hecho]** (código transmitido) |
| ambos | 902 | Urea | Sí: UREA 902 y UREA WIENER 9021 **[Hecho]** |
| ambos | 192 | Creatinina | Sí: CREA 192 **[Hecho]** ([09](09-mapeo-codigos-bs200e.md)) |
| 167541 | 481 | Hepatograma: GOT, GPT, FAL, BT, BD, BI | Sí, todos los ítems **[Lab] [Hecho]**: GOT 873, GPT 874, FAL 357, BT 1101, BD 1102, BI 1103 (calculada), más variantes Wiener ([09](09-mapeo-codigos-bs200e.md)) |
| 167541 | 174, 876, 420 | Colesterol, triglicéridos, GGT | Sí: COL 174, TG 876, GGT 420 **[Hecho]** |
| 167662 | 546 | Ionograma (Na, K) | No: equipo de iono (fuera de alcance) [Supuesto] |
| 167662 | 592 | Lactato | **Sí: LAC 592** **[Hecho]** (antes se suponía gases) |
| 167662 | 168, 05 | Cloro, ácido base | **No:** no están en la lista del equipo, que está completa **[Lab] [Hecho]** |
| ambos | 475 | Hemograma | No [Supuesto] |
| 167541 | 711, 1070 | Orina completa, hemoglobina glicada (HbA1c) | No [Supuesto] |
| 167541 | 001 | Acto bioquímico | No es determinación |
| 167662 | 1001 | Acto bioquímico internado | No es determinación |

**Corregido el 03/12 (H7a)** con la lectura de los dos PDF: 711 y 1070 están solo en 167541; 001 solo en 167541 y 1001 solo en 167662. Los nombres impresos son `1070- HEMOGLOBINA GLICADA (HbA1c)` y `168- CLORO PLASMATICO`. Así quedaron también en el catálogo.

## 3. Flujo

```mermaid
flowchart TD
  A["Sondeo periódico de la carpeta<br/>(p. ej. cada 10 s)"] --> B{"¿Archivo nuevo o cambiado?<br/>(ruta + tamaño + fecha)"}
  B -- no --> A
  B -- sí --> C{"¿Estable?<br/>mismo tamaño y fecha en 2 sondeos<br/>y se puede abrir"}
  C -- no --> A
  C -- sí --> D["Copiar a carpeta local<br/>calcular SHA-256"]
  D --> E{"¿Hash ya procesado?"}
  E -- sí --> F["Ignorar (idempotencia)"]
  E -- no --> G["Extraer palabras con coordenadas<br/>y armar renglones"]
  G --> H{"Validación estricta"}
  H -- falla --> R["Rechazado → cola de revisión<br/>con motivo y texto leído"]
  H -- ok --> I{"¿Ya existe protocolo<br/>con ese número?"}
  I -- no --> J["Crear protocolo virtual<br/>(expandir paneles por catálogo)"]
  I -- sí --> K["Nueva versión del PDF<br/>→ revisión (no se pisa)"]
  J --> L["Disparar cruce<br/>con resultados ya recibidos"]
```

### Reglas del sondeo

| Regla | Motivo | Origen |
|---|---|---|
| Sondeo periódico, no `FileSystemWatcher` | En carpetas de red el aviso de cambios puede perder o duplicar eventos. | [Decisión] D17 |
| Esperar estabilidad (mismo tamaño y fecha en dos sondeos seguidos, y apertura exclusiva posible) | No leer un PDF a medio escribir. | [Decisión] D17 |
| Copia local antes de leer | Se lee siempre lo mismo que se guardó. | [Propuesta] |
| Hash SHA-256 para idempotencia | Un mismo archivo copiado o renombrado no crea dos protocolos. Ojo: dos impresiones del mismo protocolo **no** dan el mismo hash, porque cambia la fecha de creación interna del PDF; esos casos se resuelven por número de protocolo (§6). | [Decisión] D17; la salvedad es [Hecho]: los metadatos traen `CreationDate` |
| No mover ni borrar archivos de la carpeta | La carpeta es del LIS. El middleware solo lee. | [Propuesta], verificar |
| Si la carpeta no está disponible, alerta en el estado del sistema | La recepción del equipo sigue igual. | [Propuesta] |
| Cuenta de Windows de solo lectura sobre la carpeta | Mínimo privilegio. | [Propuesta] |
| Procesar solo archivos modificados dentro de la ventana de retención | Evita releer el histórico de la carpeta al arrancar. | [Propuesta]; **decisión de MATI (03/12): 48 h**, configurable |

**Implementado en H7b (03/12):** `PdfFolderPoller` (`LabMiddleware.Orders.Pdf/Ingestion`), corriendo como servicio en el Host. Se configura en la sección `PdfFolder` de appsettings: carpeta compartida, carpeta de copias, intervalo (10 s), antigüedad máxima (48 h) y largo del número.

En cada vuelta, por cada `*.pdf` de la carpeta:
1. **Ventana:** se saltea si su fecha de modificación tiene más de 48 h. Ojo: copiar un archivo con el Explorador conserva su fecha original.
2. **Ya procesado:** se saltea si se procesó con el mismo tamaño y la misma fecha.
3. **Estable:** se procesa cuando el tamaño y la fecha no cambiaron desde la vuelta anterior y se puede abrir sin que otro lo esté escribiendo.
4. **Hash:** se lee una vez y se calcula el SHA-256. Si la base ya lo tiene, no se hace nada más.
5. **Copia:** se guarda en `{CopyFolder}/AAAA-MM-DD/{hash}.pdf`. **Decisión de MATI (03/12): la copia va a una carpeta local** (`C:\LabMiddleware\pdf-copias` en LABO-05), no a la base.
6. **Lectura:** se interpreta esa misma copia (§4) y se guarda en `pdf_document`, aceptado o rechazado.

Si la carpeta no está disponible o la base no responde, se registra una vez y se reintenta en la vuelta siguiente; nada se marca como procesado sin estar guardado. En los avisos normales del registro técnico no va el nombre del archivo: va el número de protocolo y la copia. Solo el nivel de detalle `Debug`, que está apagado, muestra la ruta de un PDF en uso. Con el nombre `P número.pdf` [Lab] esa ruta tampoco trae datos del paciente.

**Revisión del 03/12:** no hacen falta más cambios en el sondeo, por lo que confirmó el laboratorio:
- los PDF siempre se pueden leer, así que un archivo sin permiso no puede frenar a los demás;
- la carpeta se renueva cada día, así que no hay miles de archivos que consultar por la red en cada vuelta, ni memoria que crezca.

## 4. Extracción: anclas de rótulo, no coordenadas fijas

D17 decía "extracción por coordenadas". Con el formato real se ajusta así **[Propuesta]**:

1. **Extraer palabras con su posición** (PdfPig lo da).
2. **Armar renglones** agrupando palabras con la misma coordenada vertical (tolerancia de ±2 pt). En los ejemplos, palabras del mismo renglón tienen exactamente la misma Y **[Hecho]**.
3. **Encabezado por anclas:** buscar cada rótulo (`ANALISIS N0:`, `EDAD:`, `HORA:`, `PACIENTE:`, `MEDICO:`, `OBRA SOCIAL:`, `FECHA:`, `DNI:`, `SALDO PESOS:`) y tomar como valor las palabras que siguen en el mismo renglón hasta el siguiente rótulo conocido. Así no importa cuánto se corra la columna derecha.
4. **Renglón libre:** el renglón entre el de `DNI:` y el primer separador, si existe.
5. **Lista:** a partir del primer separador, cada renglón que empieza con `dígitos-` en el margen izquierdo es un estudio; los renglones sin código hasta el próximo separador son subítems del estudio anterior.
6. Las coordenadas se usan solo para armar renglones y para comprobar que todo está en la zona esperada (margen izquierdo, franja superior). La plantilla guarda rótulos y tolerancias, no rectángulos.

### Validación estricta

| Dato | Obligatorio | Validación |
|---|---|---|
| Número de protocolo | Sí | Solo dígitos. Largo configurable (hoy 6 **[Hecho]** en dos ejemplos; dejar margen, p. ej. 4 a 8). |
| Fecha | Sí | Día/mes/año válida (con o sin cero adelante), no futura. |
| Paciente | Sí | No vacío. |
| Al menos un estudio | Sí | Renglón `código- nombre`. |
| Cada código de estudio | — | Si no está en el catálogo, **no** se descarta: se guarda con su texto y el protocolo queda con aviso "código desconocido" para completar el catálogo. |
| Nombre del archivo | — | Si contiene un número, debe coincidir con el protocolo leído; si no coincide, aviso (no rechazo), porque el nombre puede tipearse a mano. |
| Una sola página | — | Si hay más de una, se leen todas en orden, con aviso hasta ver un ejemplo real de varias páginas **[Pendiente]**. |

Si falta un dato obligatorio, el PDF **no** crea un protocolo a medias: va a revisión con el motivo y el texto leído.

### Implementado en H7a (03/12)

`ProtocolPdfReader` (`LabMiddleware.Orders.Pdf/Reading`) lee un PDF con PdfPig y devuelve el pedido normalizado (`ProtocolOrder`, `Application/Orders`) o un rechazo con sus motivos.

- **Lectura:**
  - los renglones se arman por línea base, con tolerancia de 2 pt, página por página;
  - cada rótulo toma las palabras siguientes hasta el próximo rótulo;
  - el renglón libre son los renglones sin rótulo antes del primer separador, **uno o varios**, sin interpretar;
  - los estudios son los renglones `dígitos-`;
  - los subítems se guardan en orden de lectura (`GOT, BIL T, GPT, BIL D, FAL, BIL I` en el ejemplo, por las dos columnas) y sin los dos puntos.
- **Datos del paciente (decisión de MATI, 03/12):** se guardan nombre, edad, médico y obra social, además del número, la fecha, la hora y el renglón libre. **El DNI y el saldo no se extraen nunca**: el lector los saltea, y una prueba verifica que no aparecen en el pedido.
- **Motivos de rechazo (`PdfRejectionReason`):**
  - el PDF no se puede leer;
  - falta el número, o es inválido (no son solo dígitos o no tiene entre 4 y 8);
  - falta la fecha, es inválida (no es día/mes/año; `1/12/2026` y `01/12/2026` sirven las dos) o es futura;
  - falta el paciente;
  - no hay estudios.
- **Avisos que no rechazan (`PdfWarning`):** otro número en el nombre del archivo, más de una página, renglones que no son estudio ni subítem.
- **Pruebas:** los mocks se generan en la prueba con el escritor de PdfPig y copian los dos ejemplos campo por campo, con un DNI inventado. Con `datos-locales/`, los dos PDF reales dan exactamente el mismo pedido que sus mocks.

## 5. Catálogo de prácticas del LIS

El protocolo trae códigos de **práctica** del LIS, y una práctica puede ser simple, un panel o administrativa. Hace falta un catálogo editable **[Propuesta]**, que complementa el mapeo de pruebas de R27:

| Código LIS | Nombre | Tipo | Determinaciones que genera |
|---|---|---|---|
| 412 | GLUCOSA | simple | GLU |
| 902 | UREA | simple | UREA |
| 481 | HEPATOGRAMA | panel | GOT, GPT, FAL, BT, BD, BI (calculada) **[Lab]** |
| 546 | IONOGRAMA | panel | Na, K |
| 001 | ACTO BIOQUIMICO | administrativa | ninguna |

(Valores tomados de los PDF de ejemplo y de la respuesta del 30/11. Los códigos del equipo de cada ítem se completan con el PDF de prácticas del BS-200E, Q12; no se inventan.)

**Variantes de reactivo (D22).** Una misma determinación puede tener dos pruebas en el equipo: Biotécnica (por defecto) y Wiener (sufijo W). El catálogo no cambia; la variante vive en el mapeo de pruebas ([03](03-modelo-de-datos.md) `mapeo_prueba`).

Cada determinación del catálogo se vincula, si corresponde, con una prueba del equipo en el mapeo (código del equipo, unidad, decimales). Las determinaciones sin prueba en el BS-200E quedan como "no la hace este equipo" (D15).

Se expande por catálogo y no por los subítems impresos porque hay paneles sin subítems (hemograma, orina) y porque los subítems no traen código. Los subítems impresos se usan como control: si no coinciden con el catálogo, aviso.

## 6. Casos especiales

| Caso | Tratamiento |
|---|---|
| Se imprime otra vez el mismo protocolo (hash distinto por los metadatos) | Si el contenido extraído es igual, se registra el archivo y no se crea nada. Si cambió (estudios agregados o quitados), versión nueva y revisión mostrando las diferencias. No se pisa lo que el operador ya hizo. |
| Estudio que el BS-200E no hace | Estado "no la hace este equipo" (D15). |
| Determinación sin código en el equipo | Estado "sin código". Hoy no hay ninguna: todas las pruebas de la lista tienen código ([09](09-mapeo-codigos-bs200e.md)). |
| Código desconocido en el catálogo | Se guarda y se avisa para completar el catálogo. |
| PDF ilegible o con otro diseño | Rechazado con motivo. |
| Protocolo creado a mano | Permitido desde la web (origen "manual"). |

## 7. Edición del protocolo

Número, datos del paciente y determinaciones son editables desde la web (D6). Lo extraído queda como original y la edición se registra. Cambiar el número dispara de nuevo el cruce.

## 8. El informe final del LIS (referencia de salida)

Los otros dos archivos son informes finales validados **[Hecho]**: también "Print To PDF", carta (no A4) en un caso y A4 en el otro, de 3 y 4 páginas, con encabezado del laboratorio, datos del paciente, y una sección por estudio con método, resultado, unidad y valores de referencia.

| Observación | Uso en el diseño |
|---|---|
| Su capa de texto está **muy contaminada**: caracteres de relleno (`~`, `` ` ``) y palabras partidas letra por letra. | No se diseña ninguna lectura automática de estos informes. Si algún día se quisiera comparar la hoja con el informe final, habría que resolverlo aparte. |
| Unidades del LIS para pruebas del BS-200E: glucemia g/l con 2 decimales, urea gr/l con 2, creatinina mg/dl con 2, GOT/GPT/FAL UI/l sin decimales, bilirrubinas mgr% con 2, colesterol y triglicéridos mg/dl sin decimales, GGT U/l sin decimales. | Primer dato real para el mapeo de R27 y P-D4. GLU g/L y GOT/GPT U/L del equipo coinciden con el LIS en unidad y en decimales mostrados en pantalla **[Hecho]**. El resto está **[Pendiente]** hasta ver la configuración del equipo. |
| El separador decimal es **inconsistente** en el informe: `2.50`, `0.41` con punto; `0,97`, `11,2` con coma. | Probablemente refleja cómo se tipea en el LIS. Hay que decidir qué separador usa la hoja (Q14). Internamente no cambia nada: el valor es decimal exacto (R24). |
| El orden de secciones sigue el orden del protocolo. | Orden de la hoja (07 §3.3). |

## 9. Frontera con el núcleo

El lector entrega un **pedido normalizado** ([02](02-arquitectura-general.md) §3.2): número, fecha, hora, paciente, ubicación u observación, lista de prácticas con código y nombre, referencia al documento. La expansión de paneles la hace el núcleo con el catálogo, no el lector, para que una futura entrada por HL7 o API use el mismo catálogo.
