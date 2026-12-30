const validationMessages = new Map<string, string>([
  ['status', 'Selecciona un estado válido.'],
  ['documentType', 'Selecciona un tipo de documento válido.'],
  ['documentNumber', 'Revisa el número de documento.'],
  ['dateOfBirth', 'Ingresa una fecha de nacimiento que no sea futura.'],
  ['enrollmentDate', 'La fecha de ingreso debe estar entre el nacimiento y hoy.'],
  ['firstNames', 'Revisa los nombres del deportista o contacto.'],
  ['lastNames', 'Revisa los apellidos del deportista o contacto.'],
  [
    'contacts',
    'Revisa los datos y responsabilidades de los contactos. Los menores deben tener un acudiente con documento.',
  ],
  ['email', 'Ingresa un correo electrónico válido.'],
  ['phone', 'Revisa el número de teléfono.'],
  ['slots', 'Revisa que las franjas del horario sean válidas y no se crucen.'],
  [
    'suspension',
    'Ingresa un motivo y una fecha de inicio desde hoy. Si indicas un regreso, debe ser posterior al inicio.',
  ],
  ['name', 'Ingresa un nombre de plan de hasta 100 caracteres.'],
  ['suggestedSchedule', 'El horario sugerido no debe superar los 250 caracteres.'],
  ['amount', 'Ingresa un monto en pesos mayor que cero y con máximo dos decimales.'],
  ['effectiveFrom', 'Selecciona una fecha de vigencia válida.'],
  ['planId', 'Selecciona un plan disponible.'],
  ['kind', 'Selecciona un tipo de membresía válido.'],
  ['transactionDate', 'Ingresa la fecha real del pago. No puede ser futura.'],
  ['method', 'Selecciona un medio de pago válido.'],
  ['period', 'Selecciona un período válido.'],
  ['periods', 'Selecciona meses válidos y sin repetir.'],
  ['expectedCharges', 'Vuelve a revisar las mensualidades y sus montos.'],
  ['reason', 'Escribe un motivo válido.'],
]);

const problemMessages = new Map<string, string>([
  ['Invalid request token.', 'Recarga la página y vuelve a intentar la operación.'],
  ['Photo exceeds 2 MiB.', 'La foto no puede pesar más de 2 MB.'],
  [
    'Choose an active period that does not overlap another recorded status change.',
    'Selecciona un período activo que no se cruce con otro cambio de estado.',
  ],
  [
    'Choose a non-archived plan with a rate in effect on the selected date.',
    'Selecciona un plan disponible con una tarifa vigente en esa fecha.',
  ],
  [
    'Review the updated impact before confirming the rate.',
    'Revisa el impacto actualizado antes de confirmar la tarifa.',
  ],
  [
    'Reload the configuration and choose an available effective date for a new entry.',
    'Actualiza la información y selecciona otra fecha de vigencia.',
  ],
  [
    'The request identifier is already used by a different payment.',
    'La solicitud corresponde a otro pago. Revisa el historial antes de continuar.',
  ],
  [
    'Generate missing past or current obligations before accepting payment.',
    'Revisa las mensualidades seleccionadas. Las de períodos anteriores deben existir antes de registrar el pago.',
  ],
  [
    'A selected charge is already paid or suspended.',
    'Una mensualidad seleccionada ya está pagada o suspendida.',
  ],
  [
    'A selected charge changed. Review the individual amounts and due dates before paying.',
    'Cambió una de las mensualidades. Vuelve a revisar el monto y el vencimiento antes de confirmar.',
  ],
  [
    'Payment must equal the exact total of all selected monthly charges. Review the current amounts.',
    'El monto recibido debe ser igual al total de las mensualidades seleccionadas.',
  ],
  [
    'A charge already exists with different terms.',
    'Ya existe una mensualidad para ese período con otras condiciones.',
  ],
  [
    'A paid charge cannot be suspended. No financial records were changed.',
    'No se puede suspender una mensualidad pagada. No se hicieron cambios.',
  ],
  ['The obligation already has a recorded suspension.', 'Esta mensualidad ya está suspendida.'],
  [
    'Only a first-month charge can be adjusted, with a recorded justification.',
    'Solo puedes ajustar la primera mensualidad y debes indicar el motivo.',
  ],
  [
    'The suggested charge changed. Preview the current amount and due date again.',
    'La mensualidad sugerida cambió. Consulta de nuevo el monto y el vencimiento.',
  ],
  [
    'A concurrent billing operation changed these records. Reload and try again.',
    'Otro cambio afectó esta operación. Actualiza la información e inténtalo de nuevo.',
  ],
  [
    'The athlete is not eligible in this billing period.',
    'El deportista no está habilitado para pagar mensualidad en este período.',
  ],
  ['No applicable financial membership is configured.', 'Sin tarifa asignada para el período.'],
  [
    'There are no billable remaining sessions. Enter an agreed amount and record the reason, or leave the period uncharged.',
    'No quedan sesiones para calcular la mensualidad. Ingresa el monto acordado y el motivo, o deja el período sin cobro.',
  ],
]);

export function spanishProblemText(text: string, fallback: string): string {
  return problemMessages.get(text) ?? fallback;
}

export function spanishProblem(problem: unknown, fallback: string): string {
  if (typeof problem !== 'object' || problem === null) return fallback;
  if ('errors' in problem && typeof problem.errors === 'object' && problem.errors !== null) {
    const messages = Object.keys(problem.errors).flatMap(
      (key) => validationMessages.get(key) ?? [],
    );
    if (messages.length) return messages.join(' ');
  }
  if ('detail' in problem && typeof problem.detail === 'string') {
    return spanishProblemText(problem.detail, fallback);
  }
  if ('title' in problem && typeof problem.title === 'string') {
    return spanishProblemText(problem.title, fallback);
  }
  return fallback;
}

export function statusLabel(status: string | null): string {
  switch (status) {
    case 'active':
      return 'Activo';
    case 'inactive':
      return 'Inactivo';
    case 'suspended':
      return 'Suspendido';
    default:
      return 'Sin estado registrado';
  }
}
