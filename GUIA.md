# Guía de FlyLab 3.1

[Volver al proyecto](README.md) · [Preparar una copia nueva](Science/provenance.md#reconstrucción) · [Controles](#controles)

Si acabas de clonar el repositorio, sigue primero los pasos de instalación. Una vez compilado el proyecto, abre `Build/FlyLab.app` en el Mac. El ejecutable incluye el motor neuronal, el conectoma y el atlas. Funciona sin conexión y sin Python. Para editarlo en Unity 6000.7.0f1 abre esta carpeta y la escena [FlyLab.unity](Assets/FlyLab.unity).

![Exploración de una placa virtual en Unity](Preview.png)

[Exploración en formato Margen](Reports/Margen.mp4) · [Respuesta al azúcar en 4:3](Reports/Margen/Sacarosa.mp4) · [Exploración con los controles](Reports/Exploracion.mp4)

[Trayectorias con y sin olfato](Reports/Trayectorias.png) · [Resultados y límites](Reports/Exploracion.md) · [Método y fuentes](Science/movimiento.md) · [Registro de exploración](Reports/Exploracion-42/session.txt)

[Mover la fruta a mitad de camino](Reports/Reubicacion.png) · [Contacto y retroceso](Reports/Retroceso-comparado.png) · [Las seis patas al caminar](Reports/Pisadas.png)

## Ver la simulación como una animación de Margen

Pulsa **T** o el icono de la pantalla para presentar el experimento. **Espacio** inicia o pausa el reloj. Mueve el puntero para recuperar los controles de la esquina superior derecha. **Esc** o **T** vuelve a la mesa de trabajo. Con **E** alternas entre Margen y Laboratorio. La aplicación recuerda tu elección y al salir de la presentación recupera el estilo que tenías.

En la presentación, **G** muestra u oculta dos gráficas del último segundo. En **Exploración**, la línea de la izquierda representa la velocidad cada 15 ms y las barras de la derecha cuentan los disparos de toda la red en intervalos de 10 ms. La altura se ajusta al intervalo visible. En **Sacarosa**, las barras ámbar cuentan los disparos de las neuronas gustativas en intervalos de 10 ms. Cada marca de la fila verde corresponde a un disparo de MN9 izquierda y cada marca rosa a uno de MN9 derecha. Las cifras superiores conservan sus unidades. Al revisar un instante se ocultan los totales y las gráficas en vivo.

En la vista de **Placa** de Margen, el punto blanco marca el inicio y la línea sigue las posiciones que ya ocupó el tórax. Se conservan hasta 700 muestras espaciales en el dibujo. Al acercarse al cuerpo la línea se interrumpe para dejar ver las patas. Las curvas ámbar de **Campo de olor** representan la concentración relativa del volátil.

La escena usa las 480 posiciones del cielo de Órbita de Margen. Las estrellas solo varían de opacidad. Se dibujan después de calcular las entradas de los ojos. Las tipografías Baskerville, Futura y Menlo se cargan desde macOS. El color plateado, la luz y la transparencia afectan únicamente a la representación.

### Imágenes para edición

Con la aplicación cerrada, ejecuta `./demo --capas` desde esta carpeta. Unity vuelve a simular el ensayo de sacarosa con la semilla 42 y exporta en `Reports/Capas` tres PNG transparentes de 4096 píxeles de ancho y una copia de cada uno sobre negro. La mosca y el cerebro corresponden al mismo instante, a 1 s de contacto. En la variante sin pipeta, el instrumento se oculta solo al renderizar. La actividad sigue correspondiendo a la estimulación con sacarosa.

Puedes elegir la carpeta de salida con `FLY_LAYERS`. [Control de los bordes y la transparencia](Reports/Margen/Capas.json) · [Pruebas de imagen a 1920 × 1080](Reports/Margen/Control-1920x1080.json) · [Verificación de los vídeos](Reports/Margen/Verificacion.json)

## Primer recorrido

1. La aplicación abre **Exploración** en pausa con la semilla 42. Pulsa **Iniciar exploración** o **Espacio**. A 0,25×, un segundo de la mosca dura unos cuatro segundos de reloj.
2. Pulsa **Placa** o **M** para ver todo el escenario. Activa **Campo de olor** para ver curvas de igual concentración. Pulsa un punto libre de la placa o del minimapa para colocar la única gota de fruta. **S** retira o repone el alimento.
3. Prueba **Ojos** o **V** para ver las dos retinas geométricas. El blanco indica las barreras y el ámbar la fruta. El suelo aparece en gris en Margen y en verde azulado en Laboratorio. Para evitar obstáculos el controlador solo lee la silueta de las barreras. La búsqueda usa el olor de la fruta. El gusto necesita contacto.
4. Pulsa **P** para poner polvo en las antenas. Para generar exposiciones durante el recorrido, activa **Polvo ambiental** en **Protocolo** y reinicia. Observa las patas delanteras y la fila **Aseo**.
5. Pulsa una fila de la gráfica para abrir una célula del grupo en el circuito. Arrastra sobre las barras para pausar e inspeccionar el último segundo. Las flechas recorren intervalos de 15 ms. **Volver al presente** recupera el estado actual en pausa. **Espacio** continúa.
6. Con **R** repites la semilla, la orientación, la posición actual del alimento y las condiciones elegidas. Para comparar, deja la gota quieta y desactiva una señal en **Protocolo**. Pulsa **Restaurar** y después **Reiniciar y explorar** para recuperar la semilla 42, la gota inicial y las condiciones originales.

En **Sacarosa** puedes repetir el ensayo controlado de un segundo. Cambiar de experimento inicia una sesión nueva. Guarda el registro primero si quieres conservarlo.

## Tres pruebas para ver qué controla a la mosca

Abre **Protocolo** y pulsa **Restaurar** antes de configurar cada prueba. Conserva la semilla 42 y pulsa **Reiniciar y explorar** para empezar. El ángulo de 0° apunta a la derecha del mapa y 90° apunta hacia arriba.

| Prueba | Qué cambiar | Qué observar |
| --- | --- | --- |
| Reproducir el vídeo | Activa **Polvo ambiental** | Aparece polvo, sube la actividad de aDN1, las patas delanteras limpian las antenas y vuelve a caminar. Prueba la fruta y se alimenta a los 4,035 s simulados. |
| Empezar de espaldas | Escribe **-180** en **Orientación inicial** | Con olfato gira y empieza a comer a los 4,515 s. Repite con **Olfato** inactivo y compara las trayectorias en **Placa**. |
| Encontrar un obstáculo | Escribe **-135** en **Orientación inicial** | La pata toca el pilar y la fila **Retroceso · MDN** registra la respuesta. Repite con esa lectura inactiva. Las neuronas aún pueden disparar, pero sus disparos dejan de invertir la marcha. |

El aro blanco del atlas marca la neurona seleccionada. Pulsa el nombre de una fila de actividad para localizar una célula del grupo. En la lupa puedes escribir **oDN1**, **aDN1**, **TLA**, **MDN**, **MN9** o un ID completo de FlyWire.

[Enfoque en Laboratorio](Reports/Cabeza.mp4) · [Ensayo en Laboratorio](Reports/FlyLab.mp4) · [Resultados de sacarosa](Reports/Experimento.md) · [Registro de sacarosa](Reports/Ensayo-42/session.txt)

## Ver el cerebro dentro de la mosca

Pulsa **Cabeza** o haz clic sobre la cabeza para acercarte. La cámara adopta un ángulo que separa los dos lóbulos ópticos. Arrastra para recorrer el volumen desde otros ángulos. La diana recupera la vista de cuerpo entero.

**Cerebro**, en la esquina inferior de la vista de la mosca, alterna la transparencia. **Desenfoque** activa o desactiva la profundidad de campo de forma independiente. Ambos empiezan activados. El enfoque de la boca conserva el detalle del contacto con la gota.

En **Exploración** las ramas de marcha se iluminan en azul claro, el giro en turquesa o rosa, el gusto en ámbar, el aseo en violeta y el retroceso en naranja. Las dos MN9 conservan los colores de sus lados anatómicos. Una selección mantiene visible la rama mientras el aumento de brillo indica actividad reciente. La gráfica cuenta disparos en los últimos 1.000 ms.

Pulsa **Aplicar sacarosa** y observa los cambios de color. La estructura de referencia es gris en Margen y azul en Laboratorio. Las entradas gustativas se iluminan en ámbar, MN9 izquierda en verde y MN9 derecha en rosa. En una vista de frente, la izquierda del animal queda a tu derecha. El panel científico conserva su orientación propia. Los dos paneles siguen el mismo cursor de la gráfica incluso si amplías la mosca.

El atlas de FlyWire y la superficie de NeuroMechFly corresponden a animales distintos. La posición interna es una aproximación visual con escala uniforme del 71,4 %. La vista científica y las exportaciones conservan las coordenadas originales. [Método](Science/provenance.md) · [Comprobación del encaje](Reports/Registro-cabeza.json) · [Prueba de enfoque](Reports/Optica.json)

## Ensayo de sacarosa

1. Pulsa **Aplicar sacarosa · 1 s**. El reloj arranca cuando la gota toca el labelo y se detiene tras 1 s biológico, unos 4 s de reloj a 0,25×. La primera ejecución parte de las 21 entradas de Eon, 200 Hz por célula y semilla 42. Pulsa **Ver primer disparo MN9** para saltar a la respuesta.
2. Abre **Circuito** para ver el grupo gustativo en ámbar, MN9 izquierda en verde y MN9 derecha en rosa. Los colores aumentan con los disparos y decaen en el tiempo. La capa azul añade los árboles de las demás células que dispararon en los últimos 2 ms. El botón de la onda permite ocultarla.
3. Abre **Activas** para reunir las morfologías completas de las neuronas que dispararon en el último segundo. Puedes ampliar la vista, girarla, pulsar sobre una rama y abrir **Neurona**.
4. Guarda el registro con la flecha de descarga. En **Protocolo** conserva el grupo y la semilla, y elige **Control sin estímulo**. La gota alejada deja la entrada efectiva en 0 Hz. Cada ensayo nuevo reemplaza el registro en memoria. En **Protocolo** también puedes elegir otras semillas y el grupo **Solo LB3c**.
5. Para experimentar libremente, arrastra la gota desde la posición inicial. Para interrumpir el estímulo pulsa **Retirar gota**. La red seguirá integrando la actividad residual. Si el ensayo ya terminó, ese botón reanuda el reloj durante la retirada. El botón de reproducción también permite continuar libremente.

Hay una sola gota. Los antiguos botones numerados representaban repeticiones con semillas distintas. La semilla controla la secuencia de entrada de Poisson. Si quieres medir variabilidad, cambia únicamente la semilla.

## Cómo comprobar una conexión real

En la gráfica pulsa **MN9 izquierda** y luego **Inspeccionar**. En **Entradas**, pulsa la fila de **DNge062**. Verás la selección en cian, su pareja en rosa y los puntos medios de los 631 contactos en amarillo. La flecha de cada fila abre directamente la otra célula. La lista se ordena por magnitud del peso. El signo indica el efecto usado por el modelo y el valor absoluto, el número de contactos.

Cada línea bajo la ficha muestra los disparos de una célula en el último segundo. Pulsa el tiempo a la derecha para revisar el primero de la ventana, o pulsa una marca para saltar a ese disparo. El eje coincide con la gráfica inferior. En el ensayo de referencia puedes [revisar el único disparo de DNge062 a los 733,5 ms](Reports/Disparo-individual.png).

El icono de enfoque centra el conjunto de contactos. Pulsa un punto amarillo para consultar el identificador de sinapsis, la región y las posiciones pre y postsinápticas originales. Vuelve a pulsar el enfoque para ampliar el contacto elegido. Con suficiente aumento aparecen los extremos en los colores de sus células. El archivo de referencia [DNge062-MN9.csv](Reports/DNge062-MN9.csv) permite contrastar la exportación con la tabla de FlyWire. Las posiciones en nm son las publicadas y el punto medio en µm se calcula a partir de ellas.

### Probar si una conexión cambia la respuesta

En **Entradas** de MN9 izquierda, elige la fila **CB0553** con peso **+472**. Pulsa **Probar enlace**. FlyLab pausa la sesión y calcula dos ensayos completos en una copia de la red dentro del mismo programa. El primero conserva todas las conexiones. El segundo omite el par seleccionado en esa dirección. Ambos usan la misma semilla, el mismo grupo y la misma frecuencia. Al cerrar el cuadro recuperas tu sesión.

Con las 21 GRN, 200 Hz y semilla 42, la respuesta de MN9 izquierda cae de 60 a 15 disparos al silenciar ese enlace. El número de contactos anatómicos por sí solo no permite predecir el efecto. Repite la comparación eligiendo DNge062, con 631 contactos, para ver otra respuesta.

## Controles

| Acción | Control |
| --- | --- |
| Girar, acercar y desplazar | Arrastre, rueda, Mayús + arrastre o botón secundario |
| Acercar la cabeza y ver la red | H, botón Cabeza o clic en la cabeza |
| Alternar la transparencia | B o botón Cerebro en la vista de la mosca |
| Activar o desactivar la profundidad de campo | D o botón Desenfoque |
| Ver obstáculos o acercarse a la boca | Iconos de placa y enfoque sobre la vista del animal |
| Restaurar cámara, ampliar una vista | Diana y esquinas de cada panel |
| Aplicar o retirar la gota | S o clic sobre la gota |
| Pausar o continuar | Espacio |
| Revisar el mapa en un instante | Clic o arrastre en la gráfica |
| Revisar 1 ms anterior o posterior | Flechas izquierda y derecha |
| Avanzar el modelo 1 ms y pausar | Flecha derecha fuera de la revisión |
| Repetir desde cero con la misma semilla | R |
| Buscar por ID, tipo, MN9 o azúcar | F o lupa. Los filtros muestran el atlas, las activas o las entradas |
| Salir de la revisión, cerrar o volver | Esc |
| Cambiar velocidad biológica | Botón de velocidad, de 0,1× a 1× |

**Cerebro** ubica las células en el espacio anatómico FAFB. Para que el mapa general siga siendo legible, usa las superficies de 78 regiones, las referencias anotadas y cuatro vértices publicados por célula. **Neurona** carga el árbol completo del ID seleccionado. El conjunto de la vista **Activas** se actualiza hasta diez veces por segundo mientras se ejecuta el ensayo. El motor sigue integrando a 0,1 ms en todas las vistas.

La gráfica abarca 1 s. La fila ámbar cuenta disparos de las GRN que reciben la entrada, en intervalos de 10 ms. Cada marca verde o rosa corresponde a un disparo de MN9. Los totales a la derecha cubren la ventana visible. El cursor histórico pausa la integración y consulta los disparos ya registrados. En revisión, el mapa muestra la actividad hasta el cursor y la lectura en ms indica cuánto ha pasado desde el último disparo visible de la célula. La postura, los totales y la sesión se conservan en el instante de pausa. **Volver al presente** recupera la lectura de voltaje.

## Resultado de referencia

Una sesión nueva empieza en reposo. El contacto de la gota se mide con la geometría de la escena. El usuario elige la frecuencia de entrada por neurona. Esa frecuencia es una estimulación eléctrica modelada y carece de una equivalencia calibrada en concentración de sacarosa.

| Condición durante 1 s | Semilla | Células activas | Disparos en la red | MN9 izq. | MN9 der. |
| --- | ---: | ---: | ---: | ---: | ---: |
| Control a 0 Hz | 43 | 0 | 0 | 0 | 0 |
| Selección de Eon, 21 GRN a 200 Hz | 42 | 410 | 16.330 | 60 | 89 |
| Solo las 10 LB3c, 200 Hz | 42 | 343 | 9.990 | 47 | 72 |
| Dos contactos, 230 y 310 ms a 200 Hz | 637 | 383 | 9.591 | 35 | 54 |

Los lados siguen la anotación anatómica de FlyWire v783. La MN9 izquierda es `720575940618238523` y la derecha `720575940660219265`. Las etiquetas del cuaderno de ejemplo de Eon están intercambiadas para esos dos ID. Esta corrección cambia el etiquetado de los resultados de la versión anterior.

La lista de Eon incluye 10 LB3c anotadas como sensibles al azúcar, dos LB3b de azúcar y baja salinidad, cinco LB3d de alta salinidad y metales pesados y cuatro LB4b de estímulos atractivos probables. Las 21 están anotadas a la izquierda. **Solo LB3c** es un análisis adicional que restringe las entradas a las 10 LB3c de esa lista. El resto de la red sigue participando. Esta comparación cambia tanto la identidad como el número de células estimuladas.

- [Resultados y prueba de sensibilidad](Reports/Experimento.md) con 20 semillas por frecuencia y grupo.
- [Comparación de Unity con Brian2](Reports/player-vs-brian2.csv) por ID y tiempo de cada disparo.
- [Las 410 células activas](Reports/Ensayo-42/active.csv) y [sus 16.330 disparos](Reports/Ensayo-42/spikes.csv) en la condición de referencia.
- [Los 631 contactos de DNge062 con MN9 izquierda](Reports/Ensayo-42/contacts.csv) y [efecto de silenciar CB0553 → MN9 izquierda](Reports/CB0553-MN9.csv).
- [Entradas y motoneuronas](Reports/Neuronas.csv) con IDs, tipos y transmisor predicho.
- [Procedencia, parámetros y reconstrucción](Science/provenance.md).
- [Verificación de todas las ramas](Reports/Arboles-verificados.json) y [de cada sinapsis por ID](Reports/Mapeo-sinapsis.json).

## Qué está modelado

El motor ejecuta en el Mac un modelo de integración y disparo con fuga, o LIF, para las **138.639 neuronas** del archivo procesado. Hay **15.091.983 pares dirigidos** y **54.492.922 contactos**. Unity recibe los eventos del motor C++ durante la ejecución. La red calcula las descargas de MN9 a partir de sus conexiones. Los CSV de Brian2 sirven de referencia para las pruebas y quedan fuera del ejecutable.

La geometría neuronal procede de los esqueletos publicados, con coordenadas redondeadas a 16 nm. Cada neurona es un único compartimento eléctrico. Las ramas se usan para explorar la anatomía. El modelo asigna un retardo común por conexión y omite la propagación eléctrica a lo largo de cada dendrita, la transducción química y la dinámica muscular.

En **Exploración**, MuJoCo calcula el movimiento del cuerpo libre de NeuroMechFly y sus 87 articulaciones. La red de FlyWire se acopla cada 15 ms con un controlador de marcha que usa datos de pasos registrados. La activación externa de P9, la ganancia olfativa, los giros de evitación, la transformación de disparos en movimiento y el intervalo posterior a la ingesta son decisiones del modelo. La marcha y la ingesta simuladas carecen de validación experimental individual. [Detalles del modelo](Science/movimiento.md)

En **Sacarosa**, el cuerpo conserva una postura fija de alimentación. La extensión de la probóscide ilustra el recuento bilateral de MN9 en los últimos 50 ms. Se mantiene la referencia de Brian2, con la gota en una micropipeta y sin ajustes de ganancia olfativa.

## Exportar y reproducir

Los registros se guardan en `~/Downloads/FlyLab-AAAAMMDD-HHMMSS-fff/`. Importa los ID de 18 dígitos como **texto** si utilizas una hoja de cálculo.

| Archivo | Contenido |
| --- | --- |
| `spikes.csv` | Tiempo en milisegundos e ID de cada disparo. Se conservan los últimos 2.097.152 eventos |
| `stimulus.csv` | Intervalos de entrada efectiva en pasos de 0,1 ms, inicio incluido, final excluido |
| `active.csv` | Todas las neuronas que dispararon en la sesión, sus anotaciones y recuentos |
| `session.txt` | Semilla, duración, grupo, ID de las entradas, totales y descartes si los hubo |
| `segments.csv` | En **Neurona**, coordenadas anatómicas de cada segmento del árbol o del par en µm |
| `partners.csv` | En **Neurona**, entradas y salidas completas con sus pesos firmados |
| `contacts.csv` | Con un par seleccionado, ID de sinapsis, coordenadas de ambos extremos en nm, punto medio en µm y región |
| `comparison.csv` | Última comparación terminada para el par seleccionado. El valor 1 en `excluded` marca el ensayo sin ese enlace |
| `locomotion.csv` | En exploración, entradas sensoriales, contactos, trayectoria y disparos por vía cada 15 ms |
| `kinematics.csv` | Postura libre y 87 ángulos, pies, antenas, fase y solapamiento máximo de contacto |
| `retina.csv` y `retina.bin` | Una cadena de 721 muestras por ojo y la tabla de rayos y posiciones |
| `circuits.tsv` y `antennal.tsv` | Células de cada grupo, identificadores de FlyWire y denominadores de ganancia |

Para trabajar desde el código, cierra el reproductor y el proyecto en el Editor antes de lanzar una compilación en esa carpeta. Los scripts comprueban que haya una sola instancia. El archivo `unity-path` contiene la ruta del Editor de este Mac. Puedes sobreescribirla con la variable `UNITY_EDITOR`.

```sh
./verify --walk          # Comprueba la aplicación instalada, los datos, el movimiento y los controles
./verify --walk --reference  # También recalcula con Brian2 sesiones de marcha, aseo y retroceso
./verify --foraging      # Repite las series de búsqueda y el cambio de fruta, sin abrir una ventana
./verify --margen        # Comprueba las dos apariencias, el movimiento, los registros y el cielo
./demo --walk            # Graba la exploración de la aplicación instalada
./demo --margen          # Graba la misma exploración a pantalla limpia en 16:9
./demo --azucar          # Graba la respuesta a la sacarosa en formato Margen 4:3
./demo --capas           # Exporta mosca, mosca con gota y cerebro en PNG de 4096 px a Reports/Capas
./verify                 # Verifica datos, compila y compara el reproductor con los CSV de referencia
./verify --reference     # Además recalcula los ensayos de Brian2 y el barrido de frecuencias
./launch Compile         # Regenera la escena y construye Build/FlyLab.app
./launch Build           # Compila la escena guardada, sin regenerarla
./demo --verify          # Comprueba los resultados y graba el recorrido en Reports/FlyLab.mp4
./demo --macro           # Graba la transparencia y el desenfoque en Reports/Cabeza.mp4
```

Para regenerar los índices del conectoma y el modelo físico, consulta la [preparación de los datos](Science/provenance.md#reconstrucción).
