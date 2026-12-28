# Sports Manager — Roadmap y alcance del MVP

**Estado: aprobado por el Product Owner (PO).** Se aprueban el alcance y las exclusiones del MVP, la prioridad de Finanzas y la secuencia 00–09 con sus dependencias, criterios de aceptación y definición de terminado. El roadmap no fija fechas ni autoriza por sí solo la implementación de un hito.

## Visión y alcance

Sports Manager es una aplicación administrativa para **una sola escuela o club de tenis**. Su usuario principal es el administrador. **Finanzas es el módulo prioritario:** debe ocupar el primer lugar entre los módulos y concentrar las acciones e indicadores principales. Miembros es el acceso al expediente individual; Overview aporta contexto sin sustituir las pantallas de trabajo.

| Área | Alcance del MVP |
| --- | --- |
| Finanzas | Consultar la mensualidad actual por deportista y distinguir pagos completos, pendientes no vencidos, vencidos y abonos parciales. Mostrar recaudado, saldo por recaudar, ingresos, gastos y resultado financiero mensual, con comparación entre períodos. |
| Miembros | Administrar información personal y de contacto, uno o varios acudientes cuando corresponda, contactos de emergencia, fecha de ingreso, estado y ficha técnica deportiva. El expediente reúne ficha médica, documentos de inscripción, reglamentos aceptados e historiales de finanzas, asistencia y competiciones. |
| Asistencia | Registrar sesiones de entrenamiento, deportistas presentes, ausentes y ausencias justificadas; consultar por deportista y período, contar asistentes y no asistentes únicos y calcular porcentajes sobre sesiones programadas. |
| Ficha médica, documentos y firmas | Desde el expediente, gestionar ficha médica, datos de emergencia, documentos de inscripción y reglamentos. Cargar archivos firmados o capturar firma de deportista o acudiente, con identidad registrada del firmante, fecha y versión aceptada. |
| Competiciones | Registrar competiciones y fechas, categorías, deportistas inscritos y estados de inscripción. Mostrar el historial en el expediente. |
| Overview | Resumen operativo con prioridad financiera, comparaciones por período y enlaces a listados que expliquen los indicadores. |

**Fuera del MVP:** SaaS comercial, multi-tenancy, múltiples organizaciones o clubes, aislamiento entre tenants, suscripciones comerciales y abstracciones creadas solo para ese futuro. Tampoco incluye reservas, portal de deportistas, pasarela de pagos, contabilidad fiscal, rankings, cuadros, puntuación ni motor de torneos. Se mantiene un monolito modular con límites por funcionalidad, sin anticipar una plataforma multi-club.

### Reglas y requisitos transversales

- **Finanzas:** separar obligación, abono y saldo. Un abono puede coexistir con saldo vencido; la mora depende de la fecha y del importe restante. Distinguir lo devengado de lo cobrado y el resultado mensual del saldo de caja. Calcular comparaciones con criterios y períodos explícitos. Usar precisión decimal, moneda y redondeo acordados, registros trazables, operaciones atómicas y reintentos sin duplicación. Un abono no se registra además como ingreso manual.
- **Asistencia:** contar una sola vez a cada deportista elegible con al menos una presencia en el período. El recuento sin asistencias corresponde a elegibles con sesiones programadas y ninguna presencia; no confundirlo con deportistas sin sesiones asignadas. El porcentaje usa presencias sobre oportunidades deportista–sesión elegibles, no personas sobre sesiones. La regla para justificaciones, sesiones canceladas, datos incompletos y denominador cero se acuerda antes de implementar; sin oportunidades, mostrar «sin datos», no 0 %.
- **Identidad, autorización y privacidad:** autenticar y autorizar en servidor desde el primer flujo. Denegar por defecto y separar permisos para salud, documentos, finanzas y administración; comprobar accesos permitidos y denegados incluso por URL directa. Minimizar datos de menores y datos médicos, restringir contactos de emergencia y acordar retención y eliminación. Proteger tránsito, almacenamiento y copias, y auditar acciones sensibles sin copiar su contenido a logs.
- **Evidencia de aceptación:** asociar el registro de firma al expediente, firmante, vínculo o condición, fecha y versión del reglamento. Una nueva versión no reemplaza la evidencia anterior. La captura no se presenta como firma digital certificada ni como garantía de validez jurídica. Acordar las verificaciones de identidad y facultad del acudiente antes del uso real.
- **Experiencia y operación:** aplicar el [Design System](DESIGN_SYSTEM.md), comprobar teclado, contraste, reflujo y acceso móvil; acordar volumen, tiempos y objetivos de recuperación antes del piloto.

**MVP terminado:** en el entorno de producción, un administrador autorizado puede abrir un expediente, conciliar una mensualidad con abono parcial y saldo vencido, explicar el resultado mensual frente a otro período, cerrar una sesión de asistencia, recuperar documentación y evidencia de aceptación, y consultar una inscripción. Los indicadores coinciden con sus registros fuente. Pasan las pruebas de permisos, integridad, recuperación y flujos críticos; no quedan bloqueadores y el PO acepta el recorrido.

## Estado actual

| Estado | Evidencia |
| --- | --- |
| **Completado: cimientos técnicos** | Angular/Tailwind, ASP.NET Core, EF Core y PostgreSQL local configurados; liveness y readiness separados. El [README](README.md) documenta el arranque y [AGENTS.md](AGENTS.md) las convenciones. |
| **Parcial: Design System y App Shell** | Diseño canónico documentado. El prototipo local, todavía sin publicar, trae tokens, tema persistente, navegación adaptable y Overview de muestra. Quedan por ajustar la jerarquía a favor de Finanzas y completar la aceptación visual. |
| **Pendiente: MVP y producción** | No hay entidades de negocio declaradas en el contexto EF Core ni recorridos de autenticación o de los módulos del MVP. No se acredita un despliegue productivo. |

## Roadmap por hitos

Desde Sprint 02, cada hito entrega un corte vertical de interfaz, reglas, API y persistencia donde corresponda. Se incorporan controles con cada función y se usan datos ficticios hasta autorizar el piloto.

### Sprint 00 — Project Foundations · completado en alcance técnico

- **Objetivo y entregables:** base local reproducible de frontend, API y PostgreSQL.
- **Trabajo y dependencias:** configuración de herramientas y arranque local; no depende de módulos.
- **Aceptación e hito PO:** reconocer la base tras comprobar arranque y health checks separados.
- **Done:** fundación versionada y guía disponible; no equivale a seguridad de producto ni despliegue.

### Sprint 01 — Design System & App Shell · parcial

- **Objetivo y entregables:** shell visual y accesible, con Finanzas como módulo más prominente y Miembros en segundo nivel de prioridad.
- **Trabajo y dependencias:** sobre Sprint 00, refinar prototipo, navegación y estados de destinos no disponibles; no enlazar pantallas inexistentes.
- **Aceptación e hito PO:** aprobar jerarquía y recorrido en navegador en escritorio y móvil, temas y teclado.
- **Done:** refinamiento aceptado; build, lint y formato correctos, foco y reflujo comprobados y limitaciones registradas.

### Sprint 02 — Members & Authentication

- **Objetivo y entregables:** iniciar sesión y administrar la ficha base de deportistas del único club.
- **Trabajo y dependencias:** usa el shell de Sprint 01. Acordar campos y permisos; implementar identidad, ficha personal y técnica, contactos, múltiples acudientes, emergencia, ingreso, estado, búsqueda y recuento. El historial se integra cuando exista su módulo fuente.
- **Aceptación e hito PO:** demostrar alta, edición, búsqueda y desactivación con datos ficticios, varios acudientes y recuento coherente. Un usuario no autenticado o sin permiso no puede consultar ni modificar expedientes. PO acepta el flujo base.
- **Done:** autorización en API, migración reproducible, pruebas de estados y accesos permitidos y denegados; no hay datos sensibles en errores o logs.

### Sprint 03 — Financial Management

- **Objetivo y entregables:** mensualidades, abonos, saldos, ingresos, gastos, resultado mensual y comparación entre períodos desde Finanzas.
- **Trabajo y dependencias:** necesita miembros y autorización de Sprint 02. Acordar vencimientos, imputación, moneda, saldos iniciales y correcciones. Implementar movimientos, consultas y enlace al historial del expediente.
- **Aceptación e hito PO:** con dos períodos de referencia, demostrar casos completo, pendiente, vencido y parcial; comprobar recaudado, por recaudar, ingresos, gastos y resultado contra cifras esperadas. PO acepta reglas y recorrido.
- **Done:** conciliación con registros fuente, pruebas de redondeo, duplicados, reintentos y rollback, correcciones auditables y permisos verificados.

### Sprint 04 — Attendance Management

- **Objetivo y entregables:** registrar sesiones, presencias, ausencias y justificaciones; historial por persona, recuentos y porcentaje por período.
- **Trabajo y dependencias:** necesita miembros y autorización de Sprint 02, no Finanzas. Definir elegibilidad por sesión y tratamiento de justificaciones, cancelaciones y registros incompletos. Evitar marcas duplicadas y restringir correcciones.
- **Aceptación e hito PO:** demostrar varias sesiones con personas repetidas, con cero asistencias y sin sesiones asignadas; los recuentos únicos y el porcentaje coinciden con sus fórmulas acordadas. PO acepta los indicadores y el registro.
- **Done:** pruebas de deduplicación, períodos, conjunto vacío, justificaciones y permisos; historial disponible en el expediente.

### Sprint 05 — Medical Records, Documents & Signatures

- **Objetivo y entregables:** ficha médica, información de emergencia, documentos y aceptación de reglamentos integrados en el expediente.
- **Trabajo y dependencias:** requiere Sprint 02, no Asistencia. Acordar campos, acceso, custodia y retención. Validar archivos, usar almacenamiento privado y registrar carga de documentos firmados y captura de firma con identidad, fecha y versión.
- **Aceptación e hito PO:** demostrar una carga, una captura por deportista o acudiente y la recuperación de evidencia tras publicar otra versión. Un usuario sin permiso no accede por URL directa. PO valida protección y alcance de la firma antes de usar datos reales.
- **Done:** pruebas de autorización, carga fallida y evidencia versionada; auditoría y recuperación documentadas, sin afirmar certificación o validez jurídica.

### Sprint 06 — Competitions

- **Objetivo y entregables:** seguimiento básico de competiciones e inscripciones y consulta desde el expediente.
- **Trabajo y dependencias:** requiere miembros y autorización de Sprint 02. Registrar fechas, categorías, participantes y estados de inscripción, con reglas de transición y duplicidad acordadas.
- **Aceptación e hito PO:** registrar una competición con categorías e inscripciones de distinto estado y localizar el historial de un deportista. PO acepta que el alcance no incluye organizar partidos ni puntuar.
- **Done:** validación de referencias, estados, duplicados y permisos; sin motor, cuadro, ranking ni puntuación.

### Sprint 07 — Overview & Analytics

- **Objetivo y entregables:** panorama del mes con Finanzas primero, comparación entre períodos e indicadores de miembros y asistencia.
- **Trabajo y dependencias:** consume fuentes verificadas de Sprints 02–04. No depende de Sprints 05–06 salvo que el PO apruebe indicadores de esas áreas. Reutilizar consultas y enlazar al detalle.
- **Aceptación e hito PO:** aprobar una vista cuyos totales, recuentos y porcentajes concuerdan con el origen para el mismo período y que distingue vacío de cero.
- **Done:** reconciliación automatizada con datos de referencia; permisos, rendimiento acordado y presentación accesible comprobados.

### Sprint 08 — Administration & Security Hardening

- **Objetivo y entregables:** administrar accesos y verificar de extremo a extremo los controles introducidos desde Sprint 02.
- **Trabajo y dependencias:** sobre los módulos previos, revisar aprovisionamiento, revocación, permisos sensibles, auditoría, retención y escenarios de recuperación. No añadir un diseñador genérico de roles.
- **Aceptación e hito PO:** demostrar revocación efectiva y rechazo en expedientes, salud, documentos y finanzas, con trazabilidad de las acciones relevantes. PO acepta la preparación operativa y riesgos residuales.
- **Done:** regresiones de permisos y privacidad verificadas, revisión de integridad financiera completada y bloqueadores resueltos.

### Sprint 09 — Production & Deployment

- **Objetivo y entregables:** MVP desplegado y operable para el único club.
- **Trabajo y dependencias:** hitos anteriores aceptados; preparar entorno, secretos, TLS, migraciones, monitorización, copias y soporte. Ensayar despliegue y restauración antes de cargar datos reales.
- **Aceptación e hito PO:** demostrar el recorrido del MVP, conciliación, restricciones de acceso y restauración. PO autoriza producción y uso de datos reales.
- **Done:** verificación posdespliegue completa, documentación operativa y responsables de soporte y recuperación identificados.

## Dependencias, flujo y decisiones pendientes

- Se adopta la secuencia 00–09. Asistencia, expediente médico/documental y Competiciones dependen del expediente base, no entre sí ni de Finanzas. Se conserva Finanzas primero por prioridad; Overview espera datos e indicadores verificados. Endurecimiento consolida seguridad, no la difiere.
- El PO aprueba resultado, alcance y criterios por hito. El coordinador implementa y valida de forma autónoma, delega selectivamente y evita repetir comprobaciones vigentes. La aceptación combina demostración en navegador y pruebas automatizadas proporcionales al riesgo.
- Cada punto de control registra base Git, archivos, decisiones, comandos y resultados, bloqueos y siguiente acción para retomar tras una interrupción de cuota. Commit y push, cambios materiales de alcance y operaciones destructivas requieren autorización explícita.
- **Alineación pendiente:** [AGENTS.md](AGENTS.md) y algunos perfiles nativos aún describen un SaaS con aislamiento entre tenants. Esa premisa contradice el alcance revisado; antes de implementar Sprint 02, alinear las instrucciones aplicables con el club único y conservar las verificaciones de permisos y protección de datos. El [Design System](DESIGN_SYSTEM.md) sigue siendo la referencia visual; la prioridad de Finanzas se validará al refinar el shell en Sprint 01.
- **Decisiones funcionales por sprint:** al comienzo de cada sprint, acordar con el PO las decisiones aplicables sobre campos del expediente, roles y facultades de acudientes, reglas financieras y fórmulas de asistencia, privacidad y custodia de evidencia de firma, estados de inscripción y criterios operativos del piloto.
