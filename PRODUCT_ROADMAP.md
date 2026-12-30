# Sports Manager — Roadmap y alcance del MVP

**Estado: aprobado por el Product Owner (PO).** Se aprueban el alcance y las exclusiones del MVP, la prioridad de Finanzas y la secuencia 00–09 con sus dependencias, criterios de aceptación y definición de terminado. El roadmap no fija fechas ni autoriza por sí solo la implementación de un hito.

## Visión y alcance

Sports Manager es una aplicación administrativa para **una sola escuela o club de tenis**. Su usuario principal es el administrador. **Finanzas es el módulo prioritario:** debe ocupar el primer lugar entre los módulos y concentrar las acciones e indicadores principales. Miembros es el acceso al expediente individual; Overview aporta contexto sin sustituir las pantallas de trabajo.

| Área | Alcance del MVP |
| --- | --- |
| Finanzas | Consultar las obligaciones mensuales por deportista y distinguir pagos completos, pendientes y vencidos. Mostrar recaudado, saldo por recaudar, ingresos, gastos y resultado financiero mensual, con comparación entre períodos. |
| Miembros | Administrar información personal y de contacto, uno o varios acudientes cuando corresponda, contactos de emergencia, fecha de ingreso, estado y ficha técnica deportiva. El expediente reúne ficha médica, documentos de inscripción, reglamentos aceptados e historiales de finanzas, asistencia y competiciones. |
| Asistencia | Registrar sesiones de entrenamiento, deportistas presentes, ausentes y ausencias justificadas; consultar por deportista y período, contar asistentes y no asistentes únicos y calcular porcentajes sobre sesiones programadas. |
| Ficha médica, documentos y firmas | Desde el expediente, gestionar ficha médica, datos de emergencia, documentos de inscripción y reglamentos. Cargar archivos firmados o capturar firma de deportista o acudiente, con identidad registrada del firmante, fecha y versión aceptada. |
| Competiciones | Registrar competiciones y fechas, categorías, deportistas inscritos y estados de inscripción. Mostrar el historial en el expediente. |
| Overview | Resumen operativo con prioridad financiera, comparaciones por período y enlaces a listados que expliquen los indicadores. |

**Fuera del MVP:** SaaS comercial, multi-tenancy, múltiples organizaciones o clubes, aislamiento entre tenants, suscripciones comerciales y abstracciones creadas solo para ese futuro. Tampoco incluye reservas, portal de deportistas, pasarela de pagos, contabilidad fiscal, rankings, cuadros, puntuación ni motor de torneos. Se mantiene un monolito modular con límites por funcionalidad, sin anticipar una plataforma multi-club.

### Reglas y requisitos transversales

- **Finanzas:** separar obligación, pago, asignación y saldo. Un pago puede cubrir varias obligaciones, siempre completas; la mora depende de la fecha y de si la obligación sigue pendiente. Distinguir lo devengado de lo cobrado y el resultado mensual del saldo de caja. Calcular comparaciones con criterios y períodos explícitos. Usar precisión decimal, moneda y redondeo acordados, registros trazables, operaciones atómicas y reintentos sin duplicación. Un pago no se registra además como ingreso manual.
- **Asistencia:** contar una sola vez a cada deportista elegible con al menos una presencia en el período. El recuento sin asistencias corresponde a elegibles con sesiones programadas y ninguna presencia; no confundirlo con deportistas sin sesiones asignadas. El porcentaje usa presencias sobre oportunidades deportista–sesión elegibles, no personas sobre sesiones. La regla para justificaciones, sesiones canceladas, datos incompletos y denominador cero se acuerda antes de implementar; sin oportunidades, mostrar «sin datos», no 0 %.
- **Identidad, autorización y privacidad:** autenticar y autorizar en servidor desde el primer flujo. Denegar por defecto y separar permisos para salud, documentos, finanzas y administración; comprobar accesos permitidos y denegados incluso por URL directa. Minimizar datos de menores y datos médicos, restringir contactos de emergencia y acordar retención y eliminación. Proteger tránsito, almacenamiento y copias, y auditar acciones sensibles sin copiar su contenido a logs.
- **Evidencia de aceptación:** asociar el registro de firma al expediente, firmante, vínculo o condición, fecha y versión del reglamento. Una nueva versión no reemplaza la evidencia anterior. La captura no se presenta como firma digital certificada ni como garantía de validez jurídica. Acordar las verificaciones de identidad y facultad del acudiente antes del uso real.
- **Experiencia y operación:** aplicar el [Design System](DESIGN_SYSTEM.md), comprobar teclado, contraste, reflujo y acceso móvil; acordar volumen, tiempos y objetivos de recuperación antes del piloto.

**MVP terminado:** en el entorno de producción, un administrador autorizado puede abrir un expediente, conciliar un pago completo y un saldo vencido de obligaciones distintas, explicar el resultado mensual frente a otro período, cerrar una sesión de asistencia, recuperar documentación y evidencia de aceptación, y consultar una inscripción. Los indicadores coinciden con sus registros fuente. Pasan las pruebas de permisos, integridad, recuperación y flujos críticos; no quedan bloqueadores y el PO acepta el recorrido.

## Estado actual

| Estado | Evidencia |
| --- | --- |
| **Completado: cimientos técnicos** | Angular/Tailwind, ASP.NET Core, EF Core y PostgreSQL local configurados; liveness y readiness separados. El [README](README.md) documenta el arranque y [AGENTS.md](AGENTS.md) las convenciones. |
| **Completado: Design System y App Shell** | El PO aprobó el diseño publicado en `ab91a42`. Incluye tokens, tema persistente, navegación adaptable y Overview ficticio con Finanzas como prioridad. Task 13 consolida las convenciones de la base visual. |
| **Completado: autenticación y miembros** | El PO aceptó los tres hitos de Sprint 02 y la interfaz para esta etapa. |
| **Pendiente: MVP y producción** | No se acredita un despliegue productivo. El alcance de Finanzas está aprobado; el PO aceptó funcional y visualmente el primer hito, publicado en feature/finances como c8b6356; el PO aceptó el segundo hito, incluidos el refinamiento UX y la localización, y autorizó su publicación. |

## Roadmap por hitos

Desde Sprint 02, cada hito entrega un corte vertical de interfaz, reglas, API y persistencia donde corresponda. Se incorporan controles con cada función y se usan datos ficticios hasta autorizar el piloto.

### Sprint 00 — Project Foundations · completado en alcance técnico

- **Objetivo y entregables:** base local reproducible de frontend, API y PostgreSQL.
- **Trabajo y dependencias:** configuración de herramientas y arranque local; no depende de módulos.
- **Aceptación e hito PO:** reconocer la base tras comprobar arranque y health checks separados.
- **Done:** fundación versionada y guía disponible; no equivale a seguridad de producto ni despliegue.

### Sprint 01 — Design System & App Shell · completado

- **Objetivo y entregables:** shell visual y accesible, con Finanzas como módulo más prominente y Miembros en segundo nivel de prioridad.
- **Trabajo y dependencias:** sobre Sprint 00, refinar prototipo, navegación y estados de destinos no disponibles; no enlazar pantallas inexistentes.
- **Aceptación e hito PO:** aprobar jerarquía y recorrido en navegador en escritorio y móvil, temas y teclado.
- **Done:** refinamiento aceptado; build, lint y formato correctos, foco y reflujo comprobados y limitaciones registradas.
- **Cierre:** el PO aprobó el diseño en Task 12 y el cierre técnico y visual en Task 13. La [validación ampliada](DESIGN_SYSTEM.md#follow-up-validation-for-future-modules) de accesibilidad y rendimiento no bloquea este cierre y debe retomarse antes del despliegue en producción. El cierre no autoriza el inicio de Sprint 02.

### Sprint 02 — Members & Authentication · completado y aceptado

**Objetivo:** entregar acceso administrativo seguro y la gestión básica de deportistas del único club. Se conserva el App Shell aprobado, sus temas Light, Dark y System y la prioridad visual de Finanzas. Los hitos se aceptan en orden, con datos ficticios y comprobaciones de permisos, accesibilidad e integridad.

1. **Autenticación.** Aprovisionamiento seguro del administrador inicial, único rol inicial. Inicio de sesión con correo y contraseña, cierre, persistencia y expiración de sesión; rutas protegidas y autorización en API. Sin registro público ni cuentas para deportistas o acudientes. **Aceptación PO:** demostrar acceso permitido y denegado, recarga, cierre y expiración antes de iniciar el hito 2.
2. **Gestión de miembros.** Migraciones reproducibles, ficha individual, alta y edición. Datos obligatorios: nombres, apellidos, tipo y número de documento, fecha de nacimiento, fecha de ingreso y estado. Edad derivada. Opcionales: sexo, foto, correo, teléfono, dirección, mano dominante, notas y contacto básico de emergencia. Acudientes reutilizables, con nombres y apellidos, tipo y número de documento, teléfono y correo opcional; vínculo muchos a muchos con parentesco o relación, contacto principal y responsabilidad de pago informativa, sin obligaciones financieras. Al menos un acudiente para menores de 18 años; opcional para adultos. **Aceptación PO:** demostrar ficha, edición, reutilización de acudientes y validaciones de edad y acceso.
3. **Directorio de miembros y horarios.**
   - Búsqueda única parcial, sin distinguir mayúsculas ni tildes cuando corresponda, por nombres y apellidos del atleta, documento, correo, teléfono y nombres de acudientes vinculados. Combinarla con filtros de estado, mayoría de edad, tipo de documento e intervalo de inscripción. Incluir indicadores del club (total, activos, inactivos y menores), ordenación, paginación y acceso a perfiles. Activar y desactivar sin borrar, cambiar la identidad ni perder el historial.
   - Unificar acudientes y contactos de emergencia en personas reutilizables. Cada vínculo conserva su parentesco o relación y puede tener varias responsabilidades: acudiente, contacto principal, de pago y de emergencia. El pago es solo informativo. Exigir al menos un acudiente para menores y exigir su documento; un contacto solo de emergencia no cuenta como acudiente ni necesita documento.
   - Usar tipos de documento RC (Registro civil de nacimiento), TI (Tarjeta de identidad), CC (Cédula de ciudadanía), TE (Tarjeta de extranjería), CE (Cédula de extranjería) y PP (Pasaporte). Validar en interfaz y servidor sin imponer tipos por edad. Mantener números como texto y preservar los datos previos en la migración.
   - Administrar desde el perfil cero o más franjas semanales recurrentes con día e intervalo horario. Derivar frecuencia, duración y clasificación sin persistir totales. Combinar filtros de días específicos, rango horario, solo entre semana, solo fin de semana, ambos y sin horario. No incluye asistencia, excepciones de calendario, reemplazos, reservas ni precios.
   - **Aceptación PO:** demostrar búsqueda combinada, indicadores, navegación, cambio de estado reversible, reutilización y migración de contactos, protección de menores y edición y filtrado de horarios con datos ficticios.

**Cierre:** el PO aceptó los tres hitos: acceso administrativo, gestión de expedientes y contactos, y directorio con horarios recurrentes. La interfaz actual se acepta para esta etapa. El refinamiento visual se difiere al sprint **UI/UX Refinement & Polish**.

**Seguimiento no bloqueante:** retomar las [comprobaciones ampliadas de accesibilidad y rendimiento](DESIGN_SYSTEM.md#follow-up-validation-for-future-modules) antes del despliegue: cobertura de tecnologías de asistencia y navegadores, contraste en estados interactivos y rendimiento en dispositivos representativos.

**Seguridad de autenticación pendiente para producción:** verificar HTTPS de extremo a extremo (incluida la configuración de proxy de confianza si aplica) y persistencia protegida de las claves de ASP.NET Core Data Protection, incluida la continuidad de sesión tras reiniciar. Si se opera con varias instancias, verificar claves compartidas y un límite de intentos común.

**Exclusiones:** recuperación de contraseña, administración avanzada de usuarios y roles, revés y nivel de juego; transacciones y obligaciones financieras, ficha médica, documentos, firmas, asistencia y competiciones.

**Done:** migraciones reproducibles y pruebas automatizadas de autenticación, autorización, validación y ciclo de vida según el hito; sin datos personales en logs ni respuestas de error; demostración funcional y visual aceptada.

### Sprint 03 — Finances

**Objetivo:** administrar las finanzas de un único club sin convertir la aplicación en un ERP. Depende de Miembros y Autenticación. Finanzas comprende Overview, Collections, Transactions y Plans.

1. **Financial Foundations — aceptado por el PO y publicado en feature/finances (c8b6356).** Administrar planes estándar con sugerencias opcionales de horario; configurar tarifas COP y asignaciones con vigencias e historial. Permitir tarifa individual y membresía sin configurar. Mantener el horario real independiente y conservar referencias al archivar. Entregar Plans y configuración financiera en el perfil; marcar las demás secciones como no disponibles, sin cifras ficticias. **Aceptación PO:** demostrar planes compartidos, tarifa individual, cambio futuro sin alterar el historial, migración sin inventar asignaciones, permisos y horarios independientes.
2. **Billing & Collections — aceptado por el PO; publicación autorizada.** Generar obligaciones mensuales automática y manualmente, recuperar ejecuciones omitidas y prevenir duplicados por deportista y período. Usar America/Bogota, generación el día 1 y vencimiento global configurable (15 por defecto). Prorratear el primer mes por sesiones restantes frente al total del mes, con ajuste justificado y siete días calendario desde el ingreso si fue posterior al vencimiento ordinario. Distinguir activo, suspendido e inactivo con historial, retorno opcional y reactivación automática; admitir suspender cargos individuales sin cancelar deudas ni pagos. Registrar pagos completos de una o varias obligaciones, incluso adelantadas, sin duplicar cargos ni recalcular importes pactados. Entregar Collections e historial individual.
3. **Transactions & Expenses — pendiente.** Registrar otros ingresos, gastos y categorías, con búsqueda, filtrado y correcciones y reversiones trazables. Entregar Transactions.
4. **Financial Overview & Acceptance — pendiente.** Mostrar recaudo esperado y progreso por período de facturación; ingresos, gastos y flujo neto por fecha de transacción; obligaciones pendientes y vencidas e historial comparable. Contar cada pago una sola vez como ingreso, incluso con varias asignaciones. Validar conciliación, recuperación, permisos, accesibilidad, temas y reflujo.

**Exclusiones:** matrícula, descuentos, pagos parciales, penalidades e intereses de mora. El cargo prorrateado es una obligación completa.

**Refinamiento del hito 2 solicitado por el PO:** Recaudos debe priorizar Registrar pago, seguido por el período, los indicadores, el avance y un directorio compacto con búsqueda por nombre o documento. La generación manual es secundaria. El registro compartido de pagos debe exigir importe recibido y períodos explícitos, admitir anticipos y mostrar una confirmación antes de guardar. El detalle de mensualidades se presenta en una vista dedicada sin perder el contexto del directorio. El perfil separa Membresía de Mensualidades y pagos. Estos cambios no alteran las reglas financieras ni anticipan el hito 3.

**Idioma del producto:** español colombiano (`es-CO`) en todas las pantallas implementadas, incluidos estados, validaciones y accesibilidad. Fechas, cifras y COP usan el formato local; las fechas de negocio siguen en America/Bogota. Identificadores, contratos, código y documentación técnica se mantienen en inglés. No se agrega selector de idioma.

**Decisiones pendientes del PO:** tratamiento de un mes futuro ya pagado ante una suspensión (hito 2); importación de deudas y registros históricos (antes de implementar importación); categorías iniciales de otros ingresos y gastos (hito 3).

**Puerta de entrega:** no iniciar el hito 2 antes de revisión, aceptación y publicación del hito 1. La publicación requiere autorización explícita. El refinamiento general UI/UX se mantiene planificado por separado.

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
- El [Design System](DESIGN_SYSTEM.md) y el App Shell aprobado son la referencia visual; Finanzas conserva la prioridad acordada en Sprint 01.
- **Decisiones funcionales por sprint:** al comienzo de cada sprint, acordar con el PO las decisiones aplicables sobre campos del expediente, roles y facultades de acudientes, reglas financieras y fórmulas de asistencia, privacidad y custodia de evidencia de firma, estados de inscripción y criterios operativos del piloto.
