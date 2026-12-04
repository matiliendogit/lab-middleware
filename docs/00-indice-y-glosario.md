# Middleware de laboratorio: índice y glosario

Versión 1, 30/11/2026. **Actualización del 30/11 (tarde):** con los PDF de ejemplo se reescribió el 05 y se ajustaron el 01 (D17, P-D1, Q2, Q7, nuevas Q11 a Q15), el 03 (catálogo de prácticas, campos del protocolo), el 06 (paneles, fechas, sugerencias), el 07 (orden y ejemplo de hoja) y el 08 (pruebas de PDF, riesgos K5, K17 y K18). **Actualización del 01/12:** D31 cambia a **front React separado + API REST del backend .NET** (01, 02, 07, 08, 10, 11 y `CLAUDE.md`); D32 fija **MUI** con paleta blanco, gris y azul (tema en 07 §1.1), y se agrega [RESUMEN-CONTEXTO-PROYECTO.md](RESUMEN-CONTEXTO-PROYECTO.md). Alcance: **solo el autoanalizador de química BS-200E**. Los demás equipos quedan fuera de alcance, pero la arquitectura les deja lugar (ver [02](02-arquitectura-general.md)).

Fuente técnica obligatoria: [`base_recepcion_BS-200E.md`](base_recepcion_BS-200E.md) (en adelante, **la base**). Sus requisitos se citan como R1 a R38 y sus pendientes como P1 a P11 (numeración de la sección 13 de la base).

## Documentos

**Para una lectura rápida, empezar por el [10](10-documento-final.md).**

| Archivo | Tema | Para qué sirve |
|---|---|---|
| [00-indice-y-glosario.md](00-indice-y-glosario.md) | Índice, marcas, glosario | Punto de entrada |
| [01-vision-alcance-decisiones.md](01-vision-alcance-decisiones.md) | Propósito, alcance, registro de decisiones, pendientes y preguntas abiertas | Saber qué está decidido y qué no |
| [02-arquitectura-general.md](02-arquitectura-general.md) | Módulos, fronteras, flujo, despliegue, red, stack | Entender cómo se arma el sistema |
| [03-modelo-de-datos.md](03-modelo-de-datos.md) | Esquema PostgreSQL, capa inmutable y capa de interpretación, auditoría, retención | Diseñar la base |
| [04-adaptador-bs200e.md](04-adaptador-bs200e.md) | Conexión, marco, ACK, parseo, normalización y trazabilidad R1 a R38 | Construir el receptor del BS-200E |
| [05-entrada-de-protocolos-pdf.md](05-entrada-de-protocolos-pdf.md) | Formato real del protocolo, lectura de la carpeta compartida, extracción por rótulos, catálogo de prácticas, validación y rechazo | Construir la entrada de pedidos |
| [06-cruce-y-asignacion.md](06-cruce-y-asignacion.md) | Agrupación por muestra, cruce con protocolos, cola sin asignar, repeticiones, diluciones, ediciones con marca | El corazón funcional |
| [07-interfaz-y-salida.md](07-interfaz-y-salida.md) | Pantallas conceptuales y hoja por protocolo | Diseñar la web y el PDF/impresión |
| [08-pruebas-y-riesgos.md](08-pruebas-y-riesgos.md) | Estrategia de pruebas con bytes reales y registro de riesgos | Validar antes de usar en rutina |
| [09-mapeo-codigos-bs200e.md](09-mapeo-codigos-bs200e.md) | Códigos de las 46 pruebas configuradas en el BS-200E, variantes, calculadas e inconsistencias | Cargar el mapeo |
| [10-documento-final.md](10-documento-final.md) | **Resumen consolidado**: qué hace el sistema, decisiones vigentes y pendientes | Empezar por acá |
| [11-plan-de-implementacion.md](11-plan-de-implementacion.md) | Hitos H0 a H15, estructura del repositorio (.NET 10 + front React), despliegue y checklist de instalación | Construir e instalar |
| [12-guia-instalacion-labo-05.md](12-guia-instalacion-labo-05.md) | Paso a paso en LABO-05: paquete, PostgreSQL, servicio, firewall, backup, prueba, paso al equipo, actualización y vuelta atrás | Instalar y operar |
| [RESUMEN-CONTEXTO-PROYECTO.md](RESUMEN-CONTEXTO-PROYECTO.md) | Resumen compacto y autocontenido del proyecto | Pegarlo como contexto en otra conversación |

**Por qué esta división.** Sigue la estructura sugerida con un solo ajuste: las preguntas abiertas para el laboratorio quedan juntas en el 01, junto al registro de decisiones, para que haya un solo lugar donde ver qué falta definir. La trazabilidad de R1 a R38 está completa en el 04 (aunque algunos requisitos se implementan en el 06 o el 07), porque la base es del BS-200E y conviene verificarla contra un único documento.

## Marcas de origen

Se mantienen las marcas de la base y se agregan tres propias del diseño:

| Marca | Significado |
|---|---|
| **[Hecho]** | Observado en registros o pantallas (heredado de la base). |
| **[Manual]** | Lo dice el *Host Interface Manual* V6.0 (heredado de la base). |
| **[Lab]** | Confirmado por el laboratorio (heredado de la base). |
| **[Req]** | Requisito derivado (heredado de la base; se citan como R*n*). |
| **[Pendiente]** | No observado o no definido. No se supone. |
| **[Decisión]** | Lo decidió el usuario (MATI) en la conversación del 29 y 30/11/2026. |
| **[Propuesta]** | Lo propone este diseño. Se puede cambiar sin contradecir ningún hecho. |
| **[Supuesto]** | Se asume para poder diseñar, pero hay que verificarlo. Cada supuesto figura en el registro de riesgos o de pendientes. |

Cuando una afirmación no tiene marca, es descripción del diseño (equivale a [Propuesta]).

## Glosario

| Término | Definición |
|---|---|
| **LIS final** | El sistema de información del laboratorio que ya existe, donde los bioquímicos validan. Es la fuente de verdad. Este middleware no lo reemplaza ni le escribe (por ahora). |
| **Middleware** | Este sistema. Recibe resultados de los equipos, los ordena por protocolo y genera una hoja por protocolo. |
| **Protocolo** | Número que identifica un pedido de estudios de un paciente en el LIS. Un paciente puede tener varios. **[Decisión]** |
| **PDF de protocolo** | Archivo que genera el LIS por cada protocolo, en una carpeta compartida. Trae las determinaciones pedidas. Formato **[Pendiente]**. |
| **Protocolo virtual** | Representación interna de un protocolo, armada a partir de su PDF (o, a futuro, de otra fuente). Lista las determinaciones pedidas y a cada una le asigna resultados. |
| **Determinación** | Una prueba pedida en un protocolo (por ejemplo, GLU). |
| **Prueba del equipo** | Una prueba tal como la identifica el equipo: código en `OBX-3` (por ejemplo, 412) y nombre corto en `OBX-4` (GLU). |
| **Práctica LIS** | Código del LIS que figura en el protocolo (`412- GLUCOSA`). Puede ser simple, un panel (`481- HEPATOGRAMA`, que agrupa GOT, GPT, etc.) o administrativa (`001- ACTO BIOQUIMICO`). |
| **Catálogo de prácticas** | Tabla editable que dice en qué determinaciones se expande cada práctica. |
| **Mapeo de prueba** | Tabla editable que vincula código del equipo, código y nombre en el LIS, unidad y decimales (R27). |
| **Mensaje** | Un mensaje HL7 completo, entre `<VT>` y `<FS><CR>`. En el BS-200E trae una sola prueba **[Hecho]**. |
| **Muestra del equipo** | Grupo de mensajes que el equipo atribuye a un mismo tubo. Se agrupa por `OBR-3` + `OBR-7` + `PID-5` (R21). |
| **Resultado recibido** | Un valor de un mensaje, tal como llegó. Inmutable. |
| **Interpretación** | Todo lo que el sistema o el operador decide sobre un resultado: a qué protocolo va, qué valor se muestra, con qué marca. Editable, con historial. |
| **Sin asignar** | Resultado o muestra que no se pudo vincular con certeza a un protocolo y espera que el operador decida. |
| **Revisión** | Cola de casos dudosos definidos por la base (R34): sin protocolo, protocolo repetido, grupo inconsistente, duplicado. |
| **Marca de edición** | Indicador visible de que un valor mostrado difiere del recibido (dilución, corrección, etc.). En la hoja impresa es una sola marca **[Decisión]**. |
| **Adaptador de equipo** | Módulo que habla el protocolo de un equipo concreto y entrega resultados normalizados al núcleo. |
| **Diario (journal)** | Archivo de solo agregado en disco donde se escriben los bytes de cada mensaje antes de confirmar (R8, R12). |
| **PC host** | La PC siempre encendida donde corren el middleware y PostgreSQL. **[Decisión]** |
| **Puesto** | Cada PC de la LAN desde donde se consulta la web. Hasta 4 simultáneos. **[Decisión]** |
| **API** | Interfaz HTTP (REST, JSON) del backend .NET. Es la única vía de acceso al núcleo: la usan el front y, a futuro, otros clientes. Su contrato se publica en formato OpenAPI. **[Decisión]** D31 |
| **Front** | La aplicación web React (TypeScript) que se abre en el navegador de cada puesto. Se compila a archivos estáticos que sirve el mismo servicio. **[Decisión]** D31 |
| **PWA** | Aplicación web instalable que puede funcionar sin conexión. No es parte de la versión 1; es el formato previsto para la futura app de stock. |
