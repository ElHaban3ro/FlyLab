# FlyLab 3.1 · Qué hace la mosca al encontrar comida

[Presentación de Margen](Margen.mp4) · [Vídeo con controles](Exploracion.mp4) · [Instalación](../Science/provenance.md#reconstrucción) · [Controles](../GUIA.md#controles) · [Método y referencias](../Science/movimiento.md)

**La mosca puede dar un rodeo, perder el rastro, volver a encontrarlo o terminar el ensayo sin comer.** En 32 configuraciones nuevas con orientaciones de salida de todo el círculo, empezó a alimentarse en 29. Con el olfato desactivado lo consiguió en 7. Estos resultados describen la simulación. No miden la eficacia de búsqueda de una mosca viva.

## Reproduce la secuencia del vídeo

Pulsa **T** para ver la presentación y **G** para alternar los registros del último segundo. **Esc** devuelve los controles completos. Los dos vídeos de exploración muestran la misma ejecución con la semilla 42.

En **Exploración**, abre **Protocolo**, pulsa **Restaurar**, activa **Polvo ambiental** y pulsa **Reiniciar y explorar**. Mantén la semilla 42. **M** muestra la placa, **V** los dos ojos y **H** el cerebro dentro de la cabeza. Puedes pausar con **Espacio** y mover el cursor sobre las barras de actividad para reconstruir el último segundo.

| Reloj de la mosca | Qué ocurre en el vídeo |
| ---: | --- |
| 0,660 s | El recorrido acumulado desencadena la primera exposición a polvo en las antenas. |
| 0,6865 s | Se registra el primer disparo de aDN1. |
| 0,690 s | Se activa el aseo. Las patas delanteras se elevan hacia las antenas. |
| 1,245 s | El polvo llega a cero. La marcha continúa. |
| 3,555 s | Un tarso prueba la gota. |
| 3,9825 s | Se registra el primer disparo de MN9. |
| 4,035 s | La boca está en la superficie y se cumplen los criterios de alimentación. |

Los disparos llevan marcas de 0,1 ms. Los demás tiempos corresponden a los límites de intervalos de 15 ms. El vídeo abarca 5,040 s biológicos. [Sesión](Video-42/session.txt) · [Postura y señales](Video-42/locomotion.csv) · [Disparos](Video-42/spikes.csv) · [Comparación con Brian2](Video-Brian2.json)

Con la configuración inicial, sin polvo, la mosca recorre 19,40 mm, toca la gota con una pata a los 2,505 s y empieza a alimentarse a los 2,880 s. Las entradas olfativas representan volátiles de fruta. El gusto por el azúcar exige contacto. Para contar alimentación se exige contacto de la boca, entrada y actividad LB3c, una descarga reciente de MN9 y ausencia de aseo. La simulación no calcula volumen ingerido.

**Si dejas correr el reloj**, con la misma fruta y sin intervenir, la mosca alcanza el umbral de ingesta a los 4,680 s. Durante los siguientes cinco segundos la regla de saciedad suprime las entradas de olor y gusto. El animal recorre otros 36,12 mm. La entrada de olor vuelve en el intervalo que termina a los 9,690 s y empieza otra ingesta a los 11,775 s. Los tiempos corresponden a esta semilla y a la regla programada. [Ensayo de 12 s](Tras-la-ingesta.json) · [Registro completo](Tras-la-ingesta.csv)

## Qué cambia si mueves la fruta

Las tres pruebas comienzan con la misma escena, la misma semilla y una única gota. Al terminar el intervalo 66, la entrada sensorial cambia sin reiniciar ni recolocar el animal. Hasta entonces coinciden las 3.616 descargas y todos los estados registrados. La condición inferior ilustra la diferencia entre alcanzar la superficie con una pata y alimentarse.

![Cambio de posición de la gota a los 990 ms y recorrido de las tres simulaciones](Reubicacion.png)

[Trayectorias y actividad lateral](Reubicacion.csv) · [Resumen](Reubicacion.json) · [Procedimiento](../Science/relocation.py)

## Cómo se comprueba la búsqueda

En **Protocolo**, restaura los valores originales y cambia **Orientación inicial** a **−180°**. El animal empieza de espaldas a la fruta. Con el olfato activo, se alimenta a los 4,515 s. Con el olfato bloqueado recorre 56,56 mm sin probar la gota en 7,995 s. Los mapas muestran la trayectoria del tórax hasta el mismo instante. Las barras inferiores proceden de otra serie de 32 configuraciones.

![Dos trayectorias con idéntico punto de partida y duración](Trayectorias.png)

[Con olfato](Giro-42/locomotion.csv) · [Sin olfato](Giro-sin-olfato-42/locomotion.csv) · [Datos de las barras](Contraste.json)

### Orientaciones de todo el círculo

Se generaron 32 configuraciones con semilla de muestreo 161803. La posición, la orientación y la semilla neuronal de cada configuración se conservaron en las tres condiciones. Se incluyeron todos los intentos, también los que se quedaron contra una barrera. Las posiciones se sortearon dentro de la zona definida en el [programa](../Science/check_foraging.py), a 8 mm o más del inicio y fuera de los obstáculos.

| Modelo | Probó con una pata | Empezó a comer | Tocó una barrera | Mediana hasta comer entre éxitos |
| --- | ---: | ---: | ---: | ---: |
| Completo | 32/32 | **29/32** | 14/32 | 3,450 s |
| Sin olfato | 12/32 | **7/32** | 22/32 | 5,175 s |
| Sin evitación visual | 30/32 | **21/32** | 25/32 | 3,675 s |

Con olfato hubo 22 éxitos exclusivos del modelo completo y 7 éxitos compartidos. En la comparación visual hubo 18 éxitos compartidos, 11 exclusivos del modelo completo y 3 exclusivos del modelo sin evitación visual. Los sensores de contacto seguían activos. El cálculo visual utiliza la silueta de las barreras. Ver el alimento en la retina simulada no indica al controlador qué dirección tomar.

[Los 96 ensayos de esta serie](Rumbo-libre.csv) · [Resumen de todas las series](Busquedas.json)

### Otras configuraciones

| Serie | Configuraciones | Modelo completo | Sin olfato | Intervención adicional |
| --- | ---: | ---: | ---: | --- |
| [Ocho rumbos fijos, cuatro semillas por rumbo](Orientacion.csv) | 32 | 29 | 2 | 26 sin respuesta a MDN |
| [Rumbos entre −105° y 105°, semilla 314159](Contraste.csv) | 32 | 26 | 7 | 26 sin evitación visual |
| [Posiciones de desarrollo, semilla 271828](Posiciones.csv) | 48 | 44 | 13 | |
| [Ocho destinos fijos, tres semillas por destino](Forrajeo.csv) | 24 | 22 | 10 | |

Cada ensayo comparado termina tras superar 120 ms acumulados de alimentación o al completar 533 intervalos, equivalentes a 7,995 s. Se cuenta como éxito el **inicio** de la alimentación. La serie de destinos fijos añade al final ocho controles y cuatro pruebas largas, excluidos de la tabla. Se presentan los lotes por separado porque cambian las orientaciones y la selección de destinos. Los ajustes de desarrollo utilizaron parte de esos escenarios. La serie de todo el círculo se generó una vez fijado el controlador.

En total se hicieron 432 recorridos emparejados en 168 configuraciones, más 12 ensayos de control y estabilidad. En los cuatro ensayos de 25,005 s el cuerpo se mantuvo erguido y recorrió entre 130,50 y 146,38 mm. Al suprimir el impulso externo de P9 o bloquear la lectura de oDN1, el recorrido en 7,005 s se redujo a 0,0032 mm en ambos casos. Esta dependencia es una propiedad del controlador de FlyLab.

## Qué hace al toparse con un pilar

Con **−135°** y la semilla 42, el contacto de una pata delantera ocurre en el intervalo que termina a los 660 ms. La primera descarga de TLA llega a los 695,3 ms y la primera de MDN a los 761,9 ms. En los siguientes 300 ms de marcha atrás, la proyección del desplazamiento sobre el eje inicial del tórax es de −1,29 mm. Después gira y llega a la fruta.

Al bloquear la lectura motora de MDN se conserva la misma primera descarga. El animal continúa empujando el obstáculo y acumula 305 intervalos con contacto de los 351 registrados. Con la respuesta activa son 11. Estos recuentos incluyen intervalos consecutivos del mismo contacto. La prueba compara el efecto del vínculo con el controlador, sin eliminar las neuronas del grafo.

![Contacto, disparos y retroceso con la lectura de MDN activa o desactivada](Retroceso-comparado.png)

Con salida a −135° se alimentó en cuatro de cuatro semillas con retroceso y en ninguna al bloquearlo. Con salida a −90° una semilla tuvo el resultado inverso. [Registro completo](Retroceso-42/locomotion.csv) · [Registro sin lectura de MDN](Sin-retroceso-42/locomotion.csv) · [Vista de la cabeza](Retroceso.png)

## Qué realismo tiene la marcha

![Datos articulares, contactos con el suelo y desplazamiento del tórax](Pisadas.png)

El motor resuelve los movimientos de un cuerpo libre con gravedad, contactos y 87 articulaciones. En el tramo de marcha anterior al primer contacto gustativo, la mediana de avance axial fue de 6,97 mm/s. La media fue de 4,96 patas en contacto. Hubo apoyo de las seis patas en 61 de 156 muestras y el recorrido vertical de los tarsos traseros fue menor que el de los delanteros. Un contacto puede ocurrir en cualquier segmento de la pata, incluso si el extremo se mueve.

Como contexto, [DeAngelis y colaboradores](https://elifesciences.org/articles/46409v1) observaron en animales una relación entre la velocidad de marcha y el número de apoyos. La categoría de cinco apoyos tuvo su máxima probabilidad cerca de 7 mm/s. La definición experimental de apoyo y las condiciones del ensayo son distintas. La similitud de velocidad por sí sola no valida la mecánica de los pasos.

[Mediciones](Pisadas.json) · [87 ángulos y postura por intervalo](Exploracion-42/kinematics.csv) · [Criterios del análisis](../Science/movimiento.md)

## Qué se verificó y qué sigue siendo aproximado

- **Cerebro y cuerpo.** En siete sesiones se contrastaron 399.469 disparos, los recuentos de 27 grupos neuronales y 3.545.878 muestras de la retina en 2.459 intervalos. Se cotejaron todas las posturas registradas en Unity con el motor nativo y se recalculó una muestra de ellas por cinemática directa con MuJoCo. [Verificación](Movimiento-verificado.json) · [Rendimiento](Rendimiento-marcha.txt)
- **Tiempo de ejecución.** El reproductor 3.1 con Metal a 1440 × 900 y un objetivo de 0,25× alcanzó 56,77 fotogramas por segundo y 0,237 segundos biológicos por segundo de reloj. Al contrastar 4,125 s simulados, los cinco archivos de estímulos, disparos, cinemática, retina y locomoción coincidieron byte por byte con el avance por pasos. El rendimiento puede variar con la vista y la carga del Mac. [Mediciones](Rendimiento-marcha.txt)
- **Modelo eléctrico.** Con las mismas entradas, Brian2 reprodujo el orden, el tiempo y el ID de los 130.043 disparos del vídeo. [Marcha](Exploracion-42-Brian2.json) · [Polvo ambiental](Polvo-42-Brian2.json) · [Retroceso](Retroceso-42-Brian2.json) · [Control de retroceso](Sin-retroceso-42-Brian2.json)
- **Dependencia de los sentidos.** Con olfato y gusto bloqueados, al mover la fruta cambiaron 4.020 muestras de las retinas. Al retirarla cambiaron 2.298. Aun así, en las tres condiciones coincidieron los 7.285 disparos y las posturas durante 400 intervalos, equivalentes a 6 s. Desactivar la lectura de MN9 impidió la extensión y la alimentación. Desactivar la lectura de aDN1 impidió el aseo. [Controles](Controles.json)
- **Alcance biológico.** Se usa la arquitectura de bucle cerrado descrita por [Eon Systems](https://eon.systems/updates/embodied-brain-emulation). FlyLab incorpora controladores propios. El impulso de marcha P9 es externo. El campo de olor, la compensación de ganancia de 419 células, la visión geométrica, la traducción de descargas a pasos y la saciedad son aproximaciones. Faltan el circuito visual recurrente completo, la red motora del cordón nervioso ventral y la fisiología muscular. La red calcula actividad sobre el conectoma publicado. El comportamiento de este cuerpo virtual sigue pendiente de validación experimental.

Para repetir las pruebas con la aplicación cerrada, ejecuta `./verify --walk --reference` y después `./verify --foraging` en la carpeta del proyecto. Los ensayos masivos usan las mismas bibliotecas nativas que Unity y no abren ventanas. [Archivos y procedimiento](../Science/movimiento.md) · [Ensayo independiente de sacarosa](Experimento.md)
