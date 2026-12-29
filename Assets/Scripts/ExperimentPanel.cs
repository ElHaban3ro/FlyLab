using System;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench
    {
        void Conditions()
        {
            var box=Dialog("Condiciones de exploración");
            Text(box,"Desactiva una vía para repetir el ensayo o añade polvo ambiental. La exposición al polvo depende de la distancia recorrida y la semilla.","copy");
            int flags=lab.animal.Flags;
            bool restore=false;
            var items=new[]{
                ("Olfato · DM1 y VA2",1),("Gusto · LgAG2 y LB3c",2),("Impulso de marcha · P9",4),
                ("Lectura de marcha · oDN1",128),("Giro · DNa01 y DNa02",64),
                ("Alimentación · MN9",16),("Aseo · aDN1",32),("Retroceso · MDN",1024),
                ("Visión de obstáculos",256),("Ajuste del lóbulo antenal",8),
                ("Polvo ambiental",Embodiment.AirDust)
            };
            var toggles=new Button[items.Length];
            void UpdateToggles()
            {
                for(int i=0;i<items.Length;i++)
                {
                    bool on=((flags&items[i].Item2)!=0)==(items[i].Item2==Embodiment.AirDust);
                    toggles[i].text=on?"Activo":"Inactivo";
                    toggles[i].EnableInClassList("flag-on",on);
                }
            }
            for(int i=0;i<items.Length;i++)
            {
                var item=items[i];
                var row=Box(box,"row");row.style.height=32;
                Text(row,item.Item1,"medium");Space(row);
                toggles[i]=ActionButton(row,"",()=>{flags^=item.Item2;UpdateToggles();},"flag");
                toggles[i].name="flag"+item.Item2;
                if(Editorial)Box(toggles[i],"flag-indicator").pickingMode=PickingMode.Ignore;
            }
            UpdateToggles();
            Box(box,"rule");
            var rng=Box(box,"row");Text(rng,"Semilla","medium");Box(rng).Width(12);
            var field=new IntegerField{value=brain.Seed}.AddTo(rng,"field");field.Width(130);
            Space(rng);Text(rng,"Orientación inicial (°)","medium");Box(rng).Width(12);
            var angle=new IntegerField{value=lab.animal.InitialHeading,name="initialHeading"}.AddTo(rng,"field");
            angle.Width(85);
            Hint(angle,"De −180° a 180°. En el mapa, 0° mira a la derecha, 90° hacia arriba y 180° a la izquierda.");
            Text(box,"La lectura controla el movimiento. Desactivarla conserva los disparos en pantalla. Sin el ajuste olfativo la red puede saturarse.","copy small");
            var buttons=Box(box,"row");
            var reset=ActionButton(buttons,"Restaurar",()=>{
                restore=true;flags=0;field.value=42;angle.value=Embodiment.DefaultHeading;UpdateToggles();
            },"button-border grow");
            reset.name="resetProtocol";
            Hint(reset,"Al reiniciar, repone la gota en el lugar inicial con la semilla 42 y las condiciones originales.");
            Box(buttons).Width(10);
            ActionButton(buttons,"Reiniciar y explorar",()=>{
                int seed=Math.Max(0,field.value);
                if(angle.value< -180 || angle.value>180){Notice("Elige una orientación entre −180° y 180°.");return;}
                int heading=angle.value;
                if(restore)lab.animal.SetFood(Embodiment.DefaultFood,true);
                CloseModal();lab.Explore(true,true,seed,flags,heading);
            },"primary grow").name="startWalk";
        }
        void WalkingGuide()
        {
            var box=Dialog("Exploración en la placa");
            Text(box,"Una gota de fruta, dos sentidos","title medium");
            Text(box,"Las antenas detectan volátiles de la fruta. El azúcar solo se prueba al tocar la gota. La velocidad y el giro dependen de disparos del conectoma. Un controlador coordina las seis patas en MuJoCo.","copy");
            Text(box,"Pulsa el mapa para mover la gota. En Placa puedes ver el campo de olor. Ojos muestra 721 muestras por ojo. Las siluetas de las barreras guían el giro. Un contacto prolongado en las patas delanteras puede activar el retroceso. Con Polvo estimulas el aseo.","copy");
            Text(box,"Cómo leer la respuesta","title medium");
            Text(box,"Pulsa una fila para ver una neurona del grupo. El gráfico cuenta disparos en intervalos de 15 ms. La cifra sobre la velocidad indica cuántas patas tocan el suelo. En Protocolo puedes desactivar vías y repetir la prueba.","copy");
            Pair(box,"Espacio  /  R","Pausa o marcha  /  reiniciar");
            Pair(box,"M  /  H","Placa o seguimiento  /  cabeza");
            Pair(box,"P  /  S","Polvo  /  alimento");
            Pair(box,"B  /  D","Cerebro en la cabeza  /  desenfoque");
            Pair(box,"T  /  E  /  G","Presentación  /  estilo  /  gráficas");
            Box(box,"rule");
            Text(box,"La exploración combina el grafo de FlyWire con reglas de control, una fuente externa de actividad P9 y una ganancia olfativa ajustada. La ingesta es una respuesta simulada. Para el ensayo de referencia usa Sacarosa.","copy small");
            var row=Box(box,"row");
            Text(row,"NeuroMechFly  ·  MuJoCo 4.2  ·  FAFB 783","quiet small");Space(row);
            ActionButton(row,"Créditos",Credits,"link");
        }
    }
}
