"""Bundle attribution and third-party notices with the standalone player."""
from pathlib import Path
import os
os.chdir(Path(__file__).resolve().parent)
out=Path('../Assets/StreamingAssets/Credits.txt')
text="""FlyLab · Exploración y respuesta a la sacarosa
Versión local para explorar el conectoma de Drosophila melanogaster.

CONECTOMA Y CONTACTOS
FlyWire Consortium (2024), FlyWire Whole-brain Connectome Connectivity Data, FAFB v783.
https://doi.org/10.5281/zenodo.10676866
https://doi.org/10.1038/s41586-024-07558-y

Se filtraron pares dirigidos de identificadores presentes en el modelo y se empaquetaron los extremos de los contactos. Los puntos intermedios y los índices son derivados locales.

ÁRBOLES Y ANOTACIONES
Schlegel, P. y Jefferis, G. S. X. (2024), Supplemental Files for Schlegel et al., Nature.
https://doi.org/10.5281/zenodo.10877326
https://doi.org/10.1038/s41586-024-07686-5
https://github.com/flyconnectome/flywire_annotations
Árboles healed_ds2, selección por ID y redondeo a intervalos de 16 nm. Regiones JFRC2NP.surf.fw.zip distribuidas con fafbseg 3.2.3.
Los dos conjuntos de Zenodo se distribuyen con licencia CC BY 4.0.
https://creativecommons.org/licenses/by/4.0/

SIMULADOR
Shiu et al. (2024), A Drosophila computational brain model reveals sensorimotor processing.
https://doi.org/10.1038/s41586-024-07763-9
Datos procesados y protocolo de Eon Systems, revisión 72b04ce1436cd2a6d864bfac7d278e3a168a6d4a.
https://github.com/eonsystemspbc/fly-brain
Implementación local de las ecuaciones en C++ y visualización en Unity.

CUERPO Y EXPLORACIÓN
NeuroMechFly, FlyGym 1.2.1, NeLy, EPFL.
https://github.com/NeLy-EPFL/flygym
https://doi.org/10.1038/s41592-024-02497-y
Mallas y articulaciones de NeuroMechFly. La marcha usa ciclos de pasos medidos de FlyGym y la visión usa sus cámaras y el centro de cada omatidio.
MuJoCo 4.2.0, Google DeepMind. Licencia Apache 2.0 y avisos en MuJoCo-Licenses.txt.
La referencia de diseño es Embodied brain emulation de Eon Systems.
https://eon.systems/updates/embodied-brain-emulation
El controlador, el campo de olor, el ajuste de ganancia olfativa, el aseo y la extensión ilustrativa de la probóscide son adaptaciones locales. La vista Ojos representa geometría y no actividad de una retina biológica.

TIPOGRAFÍAS
IBM Plex Sans e IBM Plex Mono, SIL Open Font License 1.1.
https://github.com/IBM/plex
"""
for header,file in [('MODELO DE REFERENCIA','LICENSE'),('FLYGYM','FlyGym-LICENSE'),('IBM PLEX','../Assets/Resources/Fonts/LICENSE.txt')]:
    text+='\n'+header+'\n'+Path(file).read_text().strip()+'\n'
out.write_text(text,encoding='utf-8')
