# Respuesta gustativa en el conectoma adulto de FlyWire

El criterio de respuesta es que dispare al menos una de las dos motoneuronas MN9. Se cuentan las descargas por separado y se mide el tiempo desde el inicio de la entrada hasta el primer disparo de cualquiera de las dos. Las cifras son salidas del modelo LIF.

[Respuesta al azúcar en Margen](Margen/Sacarosa.mp4) · [Ensayo en Laboratorio](FlyLab.mp4) · [Ver el primer disparo motor](Primer-disparo.png) · [Ver las ramas de las células activas](Arboles.png)

## ¿Qué cambia al aplicar la gota?

| Condición | Primera MN9 derecha | Primera MN9 izquierda | Total derecha | Total izquierda | Neuronas con disparos |
| --- | ---: | ---: | ---: | ---: | ---: |
| Reposo sin entrada | — | — | 0 | 0 | 0 |
| 21 GRN, 200 Hz, semilla 42 | 25,8 ms | 27,6 ms | 89 | 60 | 410 |
| 10 LB3c, 200 Hz, semilla 42 | 44,0 ms | 55,7 ms | 72 | 47 | 343 |

En un segundo, las 21 entradas de la condición de referencia produjeron 4.034 disparos en las propias GRN y la red acumuló 16.330 disparos. Los valores de la tabla proceden del [registro de Brian2](../Science/trial0.csv) y de la [comparación con los CSV de Unity](player-vs-brian2.csv). El control parte del reposo sin ruido de fondo. Su silencio es una propiedad de este modelo y de esa inicialización.

## ¿Se repite al cambiar la semilla?

![Media de disparos por frecuencia y motoneurona con barras de desviación estándar](Respuesta.svg)

Se simularon **280 ensayos** de un segundo con reinicio entre ensayos. El barrido usa siete frecuencias por célula entre 0 y 300 Hz, dos grupos de entrada y las semillas 42 a 61. Las barras representan una desviación estándar muestral entre repeticiones. Los dos grupos difieren en la identidad y el número de entradas.

A 200 Hz, las 21 GRN produjeron una media de **61,45** disparos en MN9 izquierda y **92,10** en la derecha. Con las 10 LB3c, esos valores pasaron a **45,15** y **71,10**. La mediana del primer disparo motor fue de 26,55 ms y 34,70 ms, respectivamente. En ambos grupos se obtuvo respuesta en las 20 repeticiones a esa frecuencia. A 0 Hz ninguna de las 40 repeticiones produjo disparos. Los Hz representan frecuencia de entrada y la comparación no determina una curva de concentración química.

[Todos los ensayos](Sensibilidad.csv) · [Medias y dispersión](Respuesta.csv) · [Código del barrido](../Science/sensitivity.py)

## ¿Se corta la respuesta al retirar la gota?

El modelo recibió un pulso de 600 ms y después permaneció 400 ms sin entradas. El motor siguió integrando el estado de todas las células. Se comparó cada evento con Brian2.

| Frecuencia | Total de disparos de la red | Tras la retirada | Último disparo desde el inicio |
| --- | ---: | ---: | ---: |
| [50 Hz](pulse-50.json) | 1.506 | 20 | 624,1 ms |
| [100 Hz](pulse-100.json) | 5.633 | 61 | 629,6 ms |
| [200 Hz](pulse-200.json) | 10.279 | 292 | 628,3 ms |
| [300 Hz](pulse-300.json) | 12.910 | 252 | 637,3 ms |

La [prueba de doble contacto](recontact.json) usó la semilla 637. El primer contacto abarcó los milisegundos 120 a 350 y el segundo, los milisegundos 490 a 800. Se registraron **9.591 disparos** sin reiniciar la red entre contactos. La MN9 izquierda disparó 35 veces y la derecha 54. El [registro de Brian2](../Science/trial-recontact.csv) permite comprobar la cronología.

## ¿Depende la respuesta de los enlaces de la red?

Se pusieron a cero los pesos especificados en copias temporales, conservando la entrada de 200 Hz, las 21 GRN y las mismas 20 semillas. Se repitió la semilla 42 también en Brian2, con coincidencia exacta de cada disparo. El programa permite comprobar cualquier par dirigido desde **Neurona → Probar enlace**.

| Intervención | MN9 izquierda, semilla 42 | MN9 derecha, semilla 42 | Media izquierda, 20 semillas | Media derecha, 20 semillas |
| --- | ---: | ---: | ---: | ---: |
| Red completa | 60 | 89 | 61,45 | 92,10 |
| Silenciar las 1.550 conexiones salientes de las GRN | 0 | 0 | 0 | 0 |
| Silenciar DNge062 → MN9 izquierda, 631 contactos | 63 | 88 | 61,80 | 93,50 |
| Silenciar CB0553 → MN9 izquierda, 472 contactos | 15 | 93 | 11,90 | 91,75 |

En el primer control las GRN conservaron sus 4.034 disparos con semilla 42 y la actividad quedó confinada a esas 21 células. En la red intacta, DNge062 emitió un disparo y CB0553 emitió 67. Los resultados describen el efecto de intervenir el modelo bajo este protocolo. Cada intervención afecta también a las vías recurrentes.

[Datos de los controles](Controles.csv) · [Código de la intervención](../Science/counterfactual.py)

La [comparación de CB0553 en Unity](Comparacion.png) queda guardada en [este CSV](CB0553-MN9.csv). Los datos del ensayo principal se pueden comprobar por separado en el [registro de disparos](Ensayo-42/spikes.csv) y en la [lista de neuronas activas](Ensayo-42/active.csv).

## ¿De dónde salen los puntos amarillos?

En el [par DNge062 → MN9 izquierda](Par.png) se cotejaron los 631 registros exportados con la extracción directa del archivo de FlyWire. Cada fila conserva el identificador de sinapsis, la región y las coordenadas de los dos extremos. Los puntos amarillos señalan el punto medio. La [vista ampliada](Coordenadas.png) permite consultar un contacto por separado.

[Archivo de Unity](Ensayo-42/contacts.csv) · [Extracción de referencia](DNge062-MN9.csv) · [Recuento para los 15.091.983 pares del modelo](sites.json)

También se hizo un contraste independiente sobre todos los datos instalados. Al buscar cada sinapsis por su identificador se recuperaron los mismos participantes, las dos coordenadas XYZ y la región en los [54.492.922 registros del modelo](Mapeo-sinapsis.json). En los [138.639 árboles](Arboles-verificados.json) se conservaron las 267.988.424 relaciones entre vértices padre e hijo. El error adicional por redondeo en las ramas fue de hasta 8 nm por eje.

El [registro del par](Ensayo-42/segments.csv) contiene 30.986 segmentos. Se comprobaron ambas coordenadas de cada segmento y los [317 pesos de entrada y salida](Ensayo-42/partners.csv) de MN9 izquierda. Las dos líneas de tiempo del inspector permiten localizar el [disparo de DNge062 a los 733,5 ms](Disparo-individual.png). Aparece después del inicio de la respuesta de MN9 y, en este ensayo, no puede explicar su primer disparo.

## Qué demuestra la validación

La comparación en el reproductor usa seis ensayos. Para cada uno se cotejaron la lista ordenada de identificadores de 64 bits y los tiempos de disparo a 0,1 ms. Coincidieron los **69.518 eventos** de los seis registros, incluido el control vacío. Las pruebas de pulso de la tabla anterior se realizaron aparte con la biblioteca nativa.

La coincidencia mide la fidelidad numérica respecto al modelo de referencia. La selección de entradas, los signos de transmisión, la regla de contacto y la transformación de la salida motora en una postura tienen incertidumbres distintas. Para compararlo con animales se necesitarían registros experimentales independientes y una calibración sensorial y motora. La [procedencia](../Science/provenance.md) recoge los supuestos y las fuentes.

## Pruebas locales de la aplicación

El [registro de la última prueba](Rendimiento.txt) recoge el tiempo biológico avanzado por segundo de reloj y los fotogramas por segundo en las vistas Cerebro, Circuito y Activas. La prueba usa el reproductor compilado, Metal y una superficie de 1440 × 900 sin ventana. La carga del equipo y el tamaño de la ventana afectan a la fluidez. El vídeo tiene un paso de captura fijo de 30 fotogramas por segundo y no sirve para medir el rendimiento interactivo.

El ensayo de un clic, la selección de contactos y la comparación con y sin un enlace también se probaron a 1120 × 720 y 1920 × 963. La comprobación de instancia única se hizo intentando reservar el mismo bloqueo mientras la aplicación estaba abierta. El segundo intento fue rechazado sin lanzar otro reproductor.
