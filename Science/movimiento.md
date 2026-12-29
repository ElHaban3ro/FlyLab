# Cómo se mueve la mosca en FlyLab

[Uso de la aplicación](../GUIA.md) · [Resultados](../Reports/Exploracion.md) · [Datos de una sesión](../Reports/Exploracion-42/session.txt) · [Modelo de sacarosa](provenance.md)

## Qué se ha reproducido

El diseño sigue el ciclo que describe [Eon Systems](https://eon.systems/updates/embodied-brain-emulation). El estado del entorno genera estímulos, la red responde, un controlador traduce una pequeña parte de esa actividad en órdenes para el cuerpo y el movimiento cambia lo que percibirá la mosca a continuación. La sincronización se hace cada 15 ms biológicos. Los controladores, las correspondencias sensoriales y los valores de calibración de FlyLab son de implementación local. Esto impide interpretar las comparaciones como una réplica exacta del sistema de Eon.

Hay dos diferencias especialmente visibles. En su demostración, Eon atribuye la aproximación a la fruta a pistas gustativas invisibles. En FlyLab elegimos un campo de volátiles para buscar a distancia y reservamos el gusto para el contacto con la gota. Eon también describe un modelo visual recurrente conectado al cerebro que por el momento influye poco en sus conductas. En FlyLab la silueta geométrica de las barreras participa directamente en el cálculo de evitación. Esta simplificación permite medir su efecto al desactivarla.

En cada intervalo, [Animal.cpp](../Engine/Animal.cpp) ejecuta las siguientes operaciones.

1. Lee la postura del animal, las antenas, el contacto con el sustrato y las barreras, la posición distal de cada pata y la boca. Calcula los dos campos visuales y las concentraciones en las antenas.
2. Convierte las observaciones y el estado del controlador en frecuencias por neurona. [FlyBrain.cpp](../Engine/FlyBrain.cpp) avanza 150 pasos de 0,1 ms y conserva cada disparo con su índice y tiempo.
3. Cuenta la actividad de las poblaciones identificadas y actualiza la velocidad, el giro, la búsqueda, el aseo, el retroceso y la extensión de la probóscide.
4. [Walker.h](../Engine/Walker.h) aplica consignas articulares y adhesión a seis patas durante 300 pasos físicos de 0,05 ms. El solver determina la nueva posición del animal. El programa espera a que termine ese intervalo para calcular las siguientes entradas.

La posición de la fruta está disponible para evaluar el entorno, dibujar el mapa y registrar el ensayo. El controlador recibe las medidas locales. Carece de una ruta, una dirección a la meta o una lista de giros. [check_coupling.py](check_coupling.py) desplaza o elimina la fruta con las entradas químicas bloqueadas y compara cada disparo y postura para comprobar esta separación.

## Cerebro e identidad de las células

Se utiliza el modelo de [Shiu et al.](https://www.nature.com/articles/s41586-024-07763-9) con el grafo procesado por [Eon, revisión 72b04ce](https://github.com/eonsystemspbc/fly-brain/tree/72b04ce1436cd2a6d864bfac7d278e3a168a6d4a). Incluye 138.639 neuronas de FAFB 783, 15.091.983 pares dirigidos y 54.492.922 contactos. El [método del atlas](provenance.md) describe el origen, la orientación y las transformaciones de los datos. Los árboles se usan para la representación anatómica. Cada neurona tiene un solo compartimento eléctrico.

La membrana parte de −52 mV y el umbral es −45 mV. La constante de membrana es 20 ms, la sináptica 5 ms, el retardo 1,8 ms, el periodo refractario ordinario 2,2 ms y el peso por contacto 0,275 mV con el signo del archivo original. Cada célula estimulable tiene su propia secuencia pseudoaleatoria. En cada paso con entrada activa, la probabilidad de inyección es la frecuencia en Hz multiplicada por 0,0001 s. La inyección tiene la amplitud de 250 pesos y la refractariedad de las células de entrada sigue la convención del protocolo de estimulación. Una tasa ordenada y la tasa de descargas observada pueden diferir.

En exploración se evalúan de forma analítica los periodos subumbrales en los que, sin nuevos impulsos, la célula no puede alcanzar el umbral. La revisión con [Brian2](validate_embodied.py) vuelve a construir los impulsos externos de cada célula desde las frecuencias de entrada y la semilla, carga el grafo original y ejecuta el modelo de referencia. Solo después abre `spikes.csv` para cotejar el orden, el ID y el tiempo a 0,1 ms de cada evento. Esta prueba comprueba el cálculo eléctrico condicionado a las mismas entradas. No evalúa si la transducción, el controlador o el comportamiento son fisiológicamente correctos.

[sensorimotor.py](sensorimotor.py) resuelve por tipo y lado los [636 ID de la interfaz](../Assets/StreamingAssets/circuits.tsv) en 27 grupos. El grafo entero sigue disponible. De esos 636 ID, 616 pueden recibir una entrada externa. Los 20 restantes incluyen proyecciones y salidas que se leen o se monitorizan. Una neurona puede recibir actividad del resto del grafo incluso con su estimulación externa desactivada.

### De dónde salen los estímulos

| Señal | Grupo | Implementación y alcance |
| --- | --- | --- |
| Volátiles de fruta | 69 ORN izquierdas y 66 derechas que proyectan a DM1 o VA2 | Se mide por separado el olor local en ambos funículos. El vínculo entre esos glomérulos y la atracción por olores de alimento se basa en [Semmelhack y Wang](https://pubmed.ncbi.nlm.nih.gov/19396157/). El azúcar se representa como estímulo de contacto. |
| Gusto en las patas | 6 LgAG2 por lado | Contacto del quinto segmento tarsal con el perfil de la gota, 260 Hz en ese lado. [Tastekin y colaboradores](https://www.repository.cam.ac.uk/bitstreams/083e8179-a073-4ab3-8f32-68391534ff49/download#page=8) relacionan su arborización con Gr61a. Se trata de una asignación apetitiva probable. Se desconoce la sensibilidad exacta de cada célula a la sacarosa. |
| Gusto en la boca | 32 LB3c | 200 Hz cuando el labelo alcanza la superficie. En el ensayo fijo de sacarosa se mantiene por separado la selección de 21 entradas de Eon o sus 10 LB3c. |
| Polvo en las antenas | 229 JO-C/E izquierdas y 204 derechas | 230 Hz mientras hay polvo. Un evento manual o el generador ambiental introduce la perturbación. Se usa la población anotada de ambos lados. La relación con el aseo se apoya en [Shiu et al.](https://www.nature.com/articles/s41586-024-07763-9). |
| Contacto de una pata delantera con una barrera | 2 AN_multi_63, una por lado | La [tabla de equivalencias de Cell Type Explorer](https://reiserlab.org/celltype-explorer-drosophila-male-cns/types/AN17A026_L.html) las relaciona con las TLA. El papel de la vía ascendente y MDN se apoya en [Sen et al.](https://pubmed.ncbi.nlm.nih.gov/31813606/) y [Bidaye et al.](https://pubmed.ncbi.nlm.nih.gov/24700860/). Se estimula la ascendente ipsilateral. |
| Impulso de marcha | 2 DNp09, también llamadas P9 | Entrada externa de 125 Hz por lado con modulación bilateral y supresión durante el aseo. Es una decisión experimental para iniciar y mantener la exploración. |

En aire quieto el perfil de olor es `c = 1 / (1 + r² / 42)`, con la distancia horizontal `r` en mm. La entrada media es `42 √c` Hz, con `c` promediada entre antenas. El contraste bilateral pasa por una tangente hiperbólica para diferenciar las tasas. Las concentraciones son relativas. No hay viento, turbulencia, difusión a través de un fluido ni una calibración por compuesto. Las curvas del mapa representan ese mismo campo.

En los ensayos exploratorios, el modelo sin compensación acumulaba actividad en el lóbulo antenal y saturaba la red. El ajuste por defecto multiplica la entrada sináptica de las [419 células ALLN o ALPN con más de 850 contactos entrantes](../Assets/StreamingAssets/antennal.tsv) por `850 / número de contactos entrantes`. Es un ajuste de ganancia introducido en FlyLab. Los archivos originales permanecen intactos. Se puede quitar en **Protocolo**. El modo **Sacarosa** siempre usa los pesos originales.

### Cómo se decide cada movimiento

- **Marcha y giro.** La tasa filtrada de oDN1, anotada como DNg97, determina el avance. La diferencia bilateral de DNa02 y DNa01 modula la amplitud de cada lado. El controlador utiliza la media reciente de disparos de las ORN, el contraste bilateral y su cambio temporal para sesgar las entradas de P9. También introduce fluctuaciones correlacionadas y giros de búsqueda al perder el olor. El sesgo, las constantes de tiempo y la compensación entre lados están ajustados manualmente. La elección de vías se guía por [Eon](https://eon.systems/updates/embodied-brain-emulation) y el trabajo sobre [control del giro](https://pubmed.ncbi.nlm.nih.gov/39293446/). Es posible que un grupo no dispare en una prueba concreta.
- **Visión de barreras.** [vision.py](vision.py) toma las cámaras y el centro de cada uno de los 721 omatidios por ojo de FlyGym. [Retina.h](../Engine/Retina.h) calcula la intersección de 1.442 rayos con la geometría. En ocho sectores anteriores de cada ojo mide cuánto ocupan verticalmente las barreras y favorece un giro hacia el lado libre. La fruta se muestra en la retina y queda excluida del cálculo de evitación. También hay una respuesta directa al tacto. El cálculo visual es geométrico. FlyLab no implementa los fotorreceptores ni el modelo visual recurrente de Lappalainen que describe Eon.
- **Retroceso.** Un contador por lado sube una unidad al detectar contacto de la pata delantera y baja dos cuando se libera, entre 0 y 5. A partir de tres unidades, si persiste el contacto, se ordenan 240 Hz a la TLA de ese lado. La red calcula las descargas de las cuatro MDN a partir de sus conexiones. Un disparo de MDN puede invertir el ciclo de pasos durante 0,30 s, seguido de un giro de hasta 0,36 s. Hay 0,72 s entre posibles arranques. El mecanismo de contacto, los tiempos y el signo del giro son aproximaciones. Las 150 sinapsis directas de estas dos ascendentes a las cuatro MDN se comprueban en [audit_body.py](audit_body.py).
- **Frenado y prueba.** Se filtra DNg103 para reducir o detener la marcha, inspirado en [Sapkal et al.](https://pubmed.ncbi.nlm.nih.gov/39358520/). La diferencia entre disparos de LgAG2 favorece orientar el cuerpo durante la prueba del alimento. El campo de olor por sí mismo no activa el contacto gustativo.
- **Extensión e ingesta.** Cada disparo de MN9 con lectura habilitada abre una ventana nominal de 230 ms. La extensión se suaviza con una constante de 35 ms. Para contar un intervalo de alimentación se exige ventana de MN9, contacto de la boca, estímulo gustativo labellar, al menos un disparo de LB3c y ausencia de aseo. A los 1,8 s acumulados de alimentación se suprimen temporalmente olfato y gusto durante 5 s. Se trata de una regla de saciedad. No se calcula un volumen ingerido ni digestión.
- **Aseo.** La actividad filtrada en aDN1, anotada como DNg62, detiene la marcha y acciona las patas delanteras. El polvo solo disminuye con el gesto elevado y una distancia tarso–antena inferior a 0,26 mm. Se puede retirar manualmente. El polvo ambiental usa un generador independiente con separaciones exponenciales de media 12 mm recorridos. Esta frecuencia es ilustrativa. El usuario puede desactivarla.

## Cuerpo, placa y tiempo real

Se utiliza [NeuroMechFly v2](https://www.nature.com/articles/s41592-024-02497-y) de [FlyGym 1.2.1](https://github.com/NeLy-EPFL/flygym) con MuJoCo 4.2.0. La placa mide 30 × 22 mm. Incluye cinco pilares de 2,5 mm de alto, bordes sólidos y una gota de radio 1,84 mm con altura central de 0,179 mm. La gota es una superficie sensorial que no ofrece resistencia hidrodinámica. La posición inicial del cuerpo antes de asentar las patas es (−10,8, −2,1) mm. El rumbo inicial es 18° y la gota empieza en (8,4, 2,5) mm.

[walking.py](walking.py) compila el modelo SeqIK de cuerpo libre con masa total de 1,0255 mg, gravedad de 9.810 mm/s², 87 articulaciones rotacionales, 42 servos y seis actuadores de adhesión tarsal de ganancia 18 µN. Se usan los ciclos de `single_steps_untethered.pkl` remuestreados en 256 fases. La marcha coordina trípodes alternos y ajusta la flexión de las patas posteriores dentro del rango angular registrado. Para asearse levanta las patas delanteras entre dos posturas calculadas por cinemática inversa. El retroceso invierte el ciclo de marcha. Las fuerzas musculares individuales y los circuitos completos del cordón nervioso ventral quedan fuera del modelo.

Tras asentar las patas, la base queda libre. La posición y orientación del cuerpo proceden de la integración de contactos, gravedad y actuadores. Se trasladan a 69 piezas de la malla de microtomografía en Unity. La probóscide y el encaje visual del cerebro se aproximan por separado. El cerebro y el cuerpo proceden de individuos distintos. La distancia de la interfaz integra la posición horizontal suavizada del tórax para reducir la oscilación entre pasos. Las columnas `x_mm` e `y_mm` conservan las posiciones directas.

[MotionWorker.cs](../Assets/Scripts/MotionWorker.cs) calcula un intervalo pendiente por vez. La gráfica y el inspector consumen intervalos terminados. Unity interpola tres subintervalos de postura para el dibujo. Si el Mac se queda sin tiempo de cómputo, la simulación avanza más despacio y conserva los pasos del cerebro y el cuerpo. La velocidad elegida es un objetivo y el reloj de la interfaz indica el tiempo biológico efectivo.

## Leer y reproducir los resultados

Los registros salen en `~/Downloads/FlyLab-…`. Para mantener íntegros los identificadores de FlyWire, importa `root_id` como texto o entero de 64 bits. [Ejemplo completo con polvo ambiental](../Reports/Polvo-42/session.txt).

- `locomotion.csv` tiene 80 columnas. `end_s` marca el final de cada intervalo de 15 ms. Las observaciones sensoriales se toman al inicio y la postura se escribe al final. `P9_L` hasta `MDN_R` cuentan disparos del intervalo. Las columnas `*_in_*Hz` corresponden a frecuencias impuestas. `range_L/R` son señales normalizadas de obstáculo y contacto, sin unidades de distancia.
- Las máscaras de apoyo, colisión y gusto usan los bits 0 a 5 para delantera, media y trasera izquierdas y luego derechas. El bit 6 de colisión marca contacto con una barrera. `collision_mask` acumula contactos durante el intervalo y `support_mask` refleja el apoyo al terminarlo. Las filas de contacto no equivalen a choques independientes.
- `kinematics.csv` incluye el tiempo, siete coordenadas de la base libre, 87 ángulos, las posiciones de seis tarsos y dos funículos, la fase y el máximo solapamiento de contacto. El eje Z apunta hacia arriba. A rumbo cero, X apunta hacia delante e Y a la izquierda.
- `retina.csv` contiene dos cadenas de 721 muestras, indexadas por omatidio. A es aire, S es sustrato, P es un pilar o borde y F es fruta. `retina.bin` conserva desplazamientos, rayos y coordenadas de dibujo. `circuits.tsv` y `antennal.tsv` permiten reconstruir el mapeo neuronal.
- `spikes.csv` conserva hasta 2.097.152 disparos. `active.csv` contabiliza las células que dispararon y `stimulus.csv` registra la estimulación del labelo. El registro corporal y ocular conserva 40.000 intervalos, equivalentes a 600 segundos simulados. `session.txt` indica semilla, orientación, exposiciones ambientales y truncamientos.

**Controles.** En la máscara de `session.txt`, 1 desactiva el estímulo olfativo, 2 el gusto, 4 el impulso externo de P9, 8 la compensación antenal, 16 la lectura de MN9, 32 la de aDN1, 64 el giro, 128 la lectura oDN1, 256 la regla visual y 1024 la lectura MDN. Polvo ambiental se registra aparte. Las intervenciones en la lectura mantienen la neurona en el grafo. Los estímulos posteriores pueden cambiar porque la trayectoria ya es distinta.

**Comprobaciones locales.** Los comandos se ejecutan desde la raíz del proyecto. El primero necesita que FlyLab esté cerrado y comprueba la aplicación instalada. Los demás ensayos numéricos no abren ventanas.

```sh
./verify --walk --reference
Science/.venv/bin/python Science/check_foraging.py --headings
Science/.venv/bin/python Science/check_foraging.py --independent
Science/.venv/bin/python Science/check_foraging.py --full-circle
Science/.venv/bin/python Science/check_foraging.py --layouts
Science/.venv/bin/python Science/check_foraging.py
Science/.venv/bin/python Science/experiment_summary.py
Science/.venv/bin/python Science/relocation.py
Science/.venv/bin/python Science/feeding_cycle.py
Science/.venv/bin/python Science/behavior_figures.py
Science/.venv/bin/python Science/validate_embodied.py Reports/Video-42 Reports/Video-Brian2.json
```

[experiment_summary.py](experiment_summary.py) verifica cada combinación de semilla, orientación, posición y condición antes de contar el inicio de la alimentación. [relocation.py](relocation.py) mueve la fruta después de 66 intervalos, comprueba que la intervención conserva la postura y el reloj y coteja todos los disparos anteriores entre las tres ramas. [behavior_figures.py](behavior_figures.py) requiere `rsvg-convert` para guardar los gráficos en PNG.

El [análisis de las pisadas](../Reports/Pisadas.json) proyecta la diferencia de posición del tórax entre 45 ms antes y 45 ms después de cada muestra sobre la orientación central. La velocidad de la interfaz mide la rapidez horizontal filtrada, que incluye el movimiento lateral. Se conservan muestras posteriores a 150 ms y anteriores al primer contacto tarsal, sin elevación de aseo y con rapidez filtrada mayor que 4 mm/s. La máscara se refiere a cualquier segmento de la pata en contacto con el suelo. La altura del tarso distal es una magnitud distinta. Los contactos en la simulación no reproducen exactamente las categorías de postura definidas en vídeos experimentales.

[check_walk_player.py](check_walk_player.py) compara la salida de Unity con el motor nativo, vuelve a calcular los 27 recuentos desde los ID de los eventos y verifica la postura de las mallas con la cinemática directa de MuJoCo en Python. [audit.py](audit.py) y [audit_body.py](audit_body.py) comprueban la identidad de los archivos usados en la aplicación. [Créditos y licencias](../Assets/StreamingAssets/Credits.txt).
