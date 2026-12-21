# Into The Blue

Videojuego de rehabilitación de rodilla en realidad virtual para Meta Quest. El paciente toca con las manos peces que van pasando a su alrededor, y esquiva tiburones, mientras trabaja la movilidad de la rodilla.

## Instalación

1. Descarga el APK desde la sección Releases.
2. Activa el modo desarrollador en las gafas y conéctalas por USB.
3. Instálalo con `adb install -r IntoTheBlue.apk`.
4. Ábrelo desde la biblioteca, en "Orígenes desconocidos".

## Cómo se usa

1. Al empezar, calibra con las manos. El juego ajusta el rango de movimiento a cada paciente.
2. Toca los peces según van apareciendo. Cada pez desaparece al instante al tocarlo.
3. Cuando llegue un tiburón, esquívalo en lugar de tocarlo.
4. Entre misiones hay un descanso. Al terminar se muestra el resumen de la sesión.
5. El terapeuta puede ajustar los parámetros de la sesión desde el menú de ajustes.

## Implementado

- Calibración con las manos.
- Escenario del océano con suelo, techo e iluminación.
- Distintos tipos de pez, con un movimiento regular y siempre igual.
- Tiburón que hay que esquivar.
- Sesión por misiones con descansos.
- Menú del terapeuta y opciones avanzadas.
- Resumen de sesión.
