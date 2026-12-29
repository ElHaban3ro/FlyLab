using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static FlyLab.Controls;

namespace FlyLab
{
    internal sealed partial class Workbench
    {
        VisualElement modal;
        Label selectedCount,selectedPotential,partnerInfo,siteDetail;
        internal CellSpikes cellSpikes,peerSpikes;
        ScrollView partners;
        bool inspecting;
        Button incoming,outgoing,compare;
        bool direction=true;
        int page;
        List<(int cell,int signedWeight,int row)> links;
        readonly List<(int cell,Label label)> partnerActivity=new();
        const int PageSize=40;

        internal void Select(int neuron,int mode,bool home=true)
        {
            if(Presenting && mode==2)ToggleFigure();
            notice?.Visible(false);
            if(expanded==0)Expand(0);
            if(!home && mode==brainView.Mode && mode!=2)brainView.PickCell(neuron);
            else brainView.Select(neuron,mode);
            if(mode==2)
            {
                if(expanded==1)Expand(1);
                InspectPanel();
            }
            else
            {
                inspecting=false;partnerActivity.Clear();readout.Visible(false);readout.Clear();
                cellSpikes=peerSpikes=null;
            }
            Refresh();
        }
        void Inspect()=>Select(brainView.Neuron,2);
        internal void Back()
        {
            if(Presenting)ToggleFigure();
            else if(brainView.Cursor>=0)brainView.InspectTime(-1);
            else if(expanded>=0)Expand(expanded);
            else if(inspecting)Select(brainView.Neuron,1);
            else {brainView.Home();body.Home();}
        }
        void InspectRefresh()
        {
            if(!inspecting)return;
            int i=brainView.Neuron;
            selectedCount.text=brain.Window[i]+(brain.Window[i]==1?" disparo en 1 s":" disparos en 1 s");
            selectedPotential.text=Probe(i,"0.00");
            string tone=brainView.Peer>=0?"52deef":i==brain.Left?"59e2bd":i==brain.Right?"ff8298":brain.Kind[i]==1?"ffc05b":"98d8f4";
            cellSpikes.Refresh(i,ColorOf(tone));
            peerSpikes.Refresh(brainView.Peer,ColorOf("ff8298"));
            foreach(var row in partnerActivity)
            {
                int count=brain.Window[row.cell];
                row.label.text=count.ToString();
                row.label.style.color=ColorOf(count>0?"e8f6ff":"7589a0");
            }
            siteDetail.Visible(brainView.Site>=0);
            if(brainView.Site>=0)
            {
                var syn=brainView.Synapses[brainView.Site];
                siteDetail.text=$"Pre   {syn.Pre.x} / {syn.Pre.y} / {syn.Pre.z} nm    ·    Post   {syn.Post.x} / {syn.Post.y} / {syn.Post.z} nm";
            }
        }
        internal void CloseModal()
        {
            if(modal==null)return;
            EndComparison();
            modal.RemoveFromHierarchy();modal=null;tip.Visible(false);Blur();
        }
        VisualElement Dialog(string title)
        {
            CloseModal();tip.Visible(false);
            modal=Box(root,"modal-back");
            modal.RegisterCallback<PointerDownEvent>(e=>{if(e.target==modal)CloseModal();});
            var card=Box(modal,"modal");var header=Box(card,"row");
            Text(header,title,"modal-title");Space(header);Tool(header,"close","Cerrar",CloseModal);
            Gap(card,6);
            return card;
        }
        static void Pair(VisualElement box,string key,string value)
        {
            var line=Box(box,"row");line.style.minHeight=25;
            Text(line,key,"info-key");Text(line,value,"info-value");
        }
        static string Side(string code)=>code switch
        {
            "left"=>"Izquierda","right"=>"Derecha","center"=>"Centro",_=>"Sin lateralidad"
        };
        static string Type(Atlas.Cell c)
        {
            string label=c.Subclass switch
            {
                "sugar"=>"Azúcar",
                "sugar/low_salt"=>"Azúcar / baja salinidad",
                "high_salt/heavy_metal"=>"Alta salinidad / metales pesados",
                "putative_attractive"=>"Estímulo atractivo probable",
                "ingestion_motor_neuron"=>"Motoneurona de ingestión",
                _=>c.Subclass.Length>0?c.Subclass.Replace('_',' '):c.Class.Length>0?c.Class.Replace('_',' '):c.Group.Replace('_',' ')
            };
            return (c.Type.Length>0?c.Type+"   /   ":"")+(label.Length>0?label:"Sin clasificación");
        }
        void InspectPanel()
        {
            int n=brainView.Neuron;
            inspecting=true;
            var cell=atlas.Cells[n];
            readout.Clear();readout.Visible(true);direction=true;
            var bar=Box(readout,"row");
            Text(bar,atlas.Label(n),"modal-title");
            Space(bar);Tool(bar,"search","Buscar otra célula",Search);
            Tool(bar,"close","Volver al circuito",()=>Select(n,1));
            var line=Box(readout,"row");
            Text(line,brain.Roots[n].ToString(),"mono quiet");Tool(line,"copy","Copiar ID",CopyId);
            Space(line);selectedPotential=Text(line,"","mono");
            Gap(readout,2);
            Pair(readout,"Tipo celular",Type(cell));
            string nt=cell.Transmitter switch {
                "acetylcholine"=>"Acetilcolina","gaba"=>"GABA","glutamate"=>"Glutamato",
                "dopamine"=>"Dopamina","serotonin"=>"Serotonina","octopamine"=>"Octopamina",
                ""=>"Sin dato",_=>cell.Transmitter };
            Pair(readout,"Lado del atlas",Side(cell.Side)+"    /    Transmisor predicho · "+nt);
            if(cell.Flag!=0)
            {
                var p=cell.Point;
                Pair(readout,cell.Flag==2?"Soma":"Referencia",$"{p.x+524:0.00}   /   {255-p.y:0.00}   /   {p.z+139:0.00}  µm  ·  FAFB");
            }
            else Pair(readout,"Referencia","Sin posición anotada");
            var summary=Box(readout,"row");summary.style.height=28;
            selectedCount=Text(summary,"","medium");Space(summary);
            var tree=atlas.ReadTree(n);
            Text(summary,tree==null?"Sin esqueleto disponible":$"{tree.Fibers.Length:N0} segmentos  ·  SWC".Replace(',','.'),"quiet small");
            cellSpikes=new CellSpikes(lab,readout,"selected");
            peerSpikes=new CellSpikes(lab,readout,"peer");
            foreach(var strip in new[]{cellSpikes,peerSpikes})
            {
                Hint(strip,"Último segundo. Pulsa una marca para ver el mapa en ese instante.");
                Hint(strip.parent.Q<Button>(),"Ir al primer disparo de esta célula en la ventana visible.");
            }
            Gap(readout,8);
            var tabs=Box(readout,"row");
            var group=Box(tabs,"tabs");
            incoming=ActionButton(group,"Entradas",()=>Partners(true),"tab");
            outgoing=ActionButton(group,"Salidas",()=>Partners(false),"tab");
            Space(tabs);
            Text(tabs,"Disparos en 1 s","quiet small").Width(103);
            var weight=Text(tabs,"Peso","quiet small");weight.Width(117);
            weight.pickingMode=PickingMode.Position;
            Hint(weight,"Contactos anatómicos con el signo usado por el modelo.");
            var infoBar=Box(readout,"row");infoBar.style.height=37;
            partnerInfo=Text(infoBar,"","small one-line");partnerInfo.style.flexGrow=1;
            compare=ActionButton(infoBar,"Probar enlace",Compare,"pair-test");
            compare.name="experiment";compare.Visible(false);
            Hint(compare,"Repetir el estímulo con y sin esta conexión en una copia de la red.");
            siteDetail=Text(readout,"","axis");siteDetail.style.height=22;siteDetail.Visible(false);
            partners=new ScrollView(ScrollViewMode.Vertical);
            partners.style.flexGrow=1;partners.style.flexBasis=0;
            readout.Add(partners);
            Partners(true);
        }
        void Partners(bool inputs)
        {
            direction=inputs;
            incoming.EnableInClassList("selected",inputs);
            outgoing.EnableInClassList("selected",!inputs);
            links=brain.Connections(brainView.Neuron,inputs);
            if(brainView.Peer>=0)brainView.Select(brainView.Neuron,2);
            page=0;
            compare.Visible(false);
            partnerInfo.style.color=ColorOf("b7cbe0");
            partnerInfo.text=$"{links.Count} conexiones   ·   Elige una para ver el par en 3D";
            Populate();
        }
        void Populate()
        {
            partners.Clear();
            partnerActivity.Clear();
            partners.scrollOffset=Vector2.zero;
            for(int j=page*PageSize;j<Math.Min((page+1)*PageSize,links.Count);j++)
            {
                var entry=links[j];
                var row=Box(partners.contentContainer,"row");
                var b=ActionButton(row,"",()=>Connect(entry),"row result");
                b.userData=entry.row;b.EnableInClassList("current-pair",entry.row==brainView.Edge);
                b.style.width=StyleKeyword.Auto;b.style.flexGrow=1;
                Text(b,atlas.Label(entry.cell),"medium detail-title");
                Space(b);Text(b,brain.Roots[entry.cell].ToString(),"quiet small mono");Space(b);
                var current=Text(b,brain.Window[entry.cell].ToString(),"mono small");
                current.Width(109);current.style.unityTextAlign=TextAnchor.MiddleCenter;
                partnerActivity.Add((entry.cell,current));
                Text(b,entry.signedWeight.ToString("+0;-0;0"),entry.signedWeight>0?"mono mn-left":"mono mn-right").Width(54);
                Tool(row,"arrow","Inspeccionar esta neurona",()=>Select(entry.cell,2));
            }
            var pager=Box(partners.contentContainer,"row");
            if(page>0)ActionButton(pager,"Anterior",()=>{page--;Populate();});
            Space(pager);
            if(links.Count>0)Text(pager,$"Página {page+1} de {(links.Count+PageSize-1)/PageSize}","small quiet");
            Space(pager);
            if((page+1)*PageSize<links.Count)ActionButton(pager,"Siguiente",()=>{page++;Populate();});
        }
        internal void Connect((int cell,int signedWeight,int row) edge)
        {
            int n=brainView.Neuron;
            brainView.Select(n,2,edge.cell,edge.row,direction);
            compare.Visible(!lab.Walking);
            foreach(var button in partners.contentContainer.Query<Button>(className:"result").ToList())
                button.EnableInClassList("current-pair",button.userData is int j && j==edge.row);
            string a=atlas.Label(n),b=atlas.Label(edge.cell);
            string route=direction?b+" → "+a:a+" → "+b;
            string detail=brainView.Sites>0?$"{brainView.Sites} sitios · principal {brainView.Neuropil}":"Sin sitios localizados";
            partnerInfo.text=route+"    /    "+detail;
            partnerInfo.style.color=ColorOf("ffe6a4");
            partnerInfo.tooltip="Cian · selección. Rosa · pareja. Amarillo · contactos.";
        }
        internal void Search()
        {
            var box=Dialog("Explorador neuronal");
            Text(box,"Busca por ID, tipo celular o MN9. La columna derecha cuenta los disparos en el último segundo.","copy");
            var field=new TextField().AddTo(box,"field");
            field.name="searchText";field.maxLength=60;
            Gap(box,7);
            var filters=Box(box,"tabs");
            Button[] choices=new Button[3];
            int filter=0;
            Gap(box,8);
            // A virtual list keeps every hit reachable, including all 138,639
            // cells with an empty query. Only visible rows have UI controls.
            var active=brain.Touched.Where(i=>brain.Window[i]>0).OrderByDescending(i=>brain.Window[i]).ToArray();
            var inputs=lab.Walking?lab.animal.Channels.Take(8).SelectMany(c=>c).Concat(brain.Inputs)
                .Concat(lab.animal.Channels[23]).Concat(lab.animal.Channels[24]).ToArray():brain.Inputs;
            var atlasOrder=new[]{brain.Left,brain.Right}.Concat(brain.Inputs).Concat(
                Enumerable.Range(0,Brain.N).Where(i=>brain.Kind[i]==0)).ToArray();
            var matches=new List<int>(Brain.N);
            var results=new ListView {
                name="matches",selectionType=SelectionType.None,
                virtualizationMethod=CollectionVirtualizationMethod.FixedHeight,
                fixedItemHeight=42,reorderable=false,
                makeItem=()=>{
                    var b=ActionButton(null,"",null,"result");
                    b.clicked+=()=>{int id=(int)b.userData;CloseModal();Select(id,2);};
                    Text(b,"","medium detail-title");Space(b);
                    Text(b,"","mono small quiet");Space(b);
                    var count=Text(b,"","mono small");count.Width(46);
                    count.style.unityTextAlign=TextAnchor.MiddleRight;
                    return b;
                },
                bindItem=(b,index)=>{
                    int n=matches[index];
                    b.userData=n;
                    var name=(Label)b[0];
                    name.text=atlas.Label(n);
                    name.style.color=ColorOf(n==brain.Left?"59e2bd":n==brain.Right?"ff8298":brain.Kind[n]==1?"ffc05b":"e2edf5");
                    ((Label)b[2]).text=brain.Roots[n].ToString();
                    ((Label)b[4]).text=brain.Window[n].ToString();
                }
            };
            results.style.height=310;box.Add(results);
            Gap(box,10);
            var report=Text(box,"","small quiet");
            void List(string value)
            {
                string query=value.Trim();
                if(query.Equals("azúcar",StringComparison.OrdinalIgnoreCase)||
                   query.Equals("azucar",StringComparison.OrdinalIgnoreCase))query="sugar";
                bool numeric=long.TryParse(query,out _);
                for(int j=0;j<3;j++)choices[j].EnableInClassList("selected",j==filter);
                int[] set=filter==1?active:filter==2?inputs:atlasOrder;
                matches.Clear();
                foreach(int n in set)
                {
                    if(query!="")
                    {
                        var c=atlas.Cells[n];
                        if(numeric)
                        {
                            if(!brain.Roots[n].ToString().Contains(query))continue;
                        }
                        else if(c.Type.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 &&
                                c.Class.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 &&
                                c.Subclass.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0 &&
                                !((brain.Kind[n]!=0 || (lab.Walking && lab.animal.Group[n]>=0)) &&
                                  atlas.Label(n).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))continue;
                    }
                    matches.Add(n);
                }
                results.itemsSource=matches;
                results.RefreshItems();
                results.Q<ScrollView>().scrollOffset=Vector2.zero;
                report.text=matches.Count>0?
                    $"{matches.Count:N0} coincidencias   ·   Selecciona una célula para inspeccionarla".Replace(',','.'):
                    filter==1 && active.Length==0?"No hubo disparos en el último segundo.":"Sin coincidencias con este filtro.";
            }
            var names=new[]{"Atlas completo","Activas ("+active.Length+")","Entradas ("+inputs.Length+")"};
            for(int j=0;j<3;j++)
            {
                int pick=j;
                choices[j]=ActionButton(filters,names[j],()=>{filter=pick;List(field.value);},"tab grow");
                choices[j].name="filter"+j;
            }
            field.RegisterValueChangedCallback(e=>List(e.newValue));List("");
            field.schedule.Execute(()=>field.Focus());
        }
        internal void Protocol()
        {
            var box=Dialog("Protocolo de alimentación");
            Text(box,"Ensayo de 1 segundo","title medium");
            Text(box,"Parte del reposo y se detiene al completar 10.000 pasos. El control mantiene la gota alejada. Con sacarosa, la entrada depende del contacto con el labelo.","copy");
            Pair(box,"Modelo","LIF  ·  FlyWire v783  ·  138.639 neuronas");
            Pair(box,"Estímulo",$"Entrada de Poisson  ·  {lab.Rate} Hz por célula");
            Pair(box,"Medición","Disparos de las motoneuronas MN9");
            Box(box,"rule");
            bool restricted=brain.Restricted;
            var group=Box(box,"tabs");
            Button all=null,sugar=null;
            var hint=Text(box,"","copy small");
            void Configure(bool subset)
            {
                restricted=subset;
                all.EnableInClassList("selected",!subset);
                sugar.EnableInClassList("selected",subset);
                hint.text=subset?"Prueba adicional con las 10 células LB3c clasificadas como «sugar» entre las entradas de Eon.":
                    "Reproduce la selección de Eon. Incluye 21 neuronas gustativas de varios subtipos del lado izquierdo.";
            }
            all=ActionButton(group,"Eon  ·  21 GRN",()=>Configure(false),"tab grow");
            sugar=ActionButton(group,"Solo LB3c  ·  10 GRN",()=>Configure(true),"tab grow");
            all.name="benchmark";sugar.name="restricted";
            Configure(restricted);
            var row=Box(box,"row");
            Text(row,"Semilla aleatoria","medium");Space(row);
            var seed=new IntegerField{value=brain.Seed}.AddTo(row,"field");seed.Width(123);
            Text(box,"La misma semilla y el mismo estímulo reproducen la secuencia. Cambiar la semilla genera otra repetición.","copy");
            var buttons=Box(box,"row");
            void Run(bool apply){int value=Mathf.Max(0,seed.value);CloseModal();lab.Reset(apply,value,true,restricted);}
            ActionButton(buttons,"Control sin estímulo",()=>Run(false),"button-border grow").name="control";
            Box(buttons).Width(12);
            ActionButton(buttons,"Aplicar sacarosa",()=>Run(true),"primary grow").name="standard";
            Gap(box,10);
            Text(box,"Al iniciar se borra el registro actual. Puedes exportarlo desde la barra superior.","copy small");
        }
        internal void Guide()
        {
            var box=Dialog("Cómo leer el ensayo");
            Text(box,"Estímulo y respuesta","title medium");
            Text(box,"Pulsa S para estimular durante 1 s desde el contacto o arrastra la gota libremente. Cada GRN recibe una entrada de Poisson. Los Hz expresan frecuencia eléctrica, sin equivalencia química calibrada. La boca ilustra la actividad de ambas MN9 en 50 ms.","copy");
            Text(box,"Arrastra en la gráfica para revisar ambas vistas. Las flechas recorren el ensayo en pasos de 1 ms. En la cabeza, las GRN se iluminan en ámbar y las MN9 en verde y rosa. Las demás ramas que dispararon en los últimos 2 ms brillan en azul.","copy");
            Text(box,"Anatomía","title medium");
            Text(box,"Pulsa la cabeza o H para acercarte. B alterna la transparencia y D el desenfoque. Arrastra para girar, usa la rueda para ampliar o Mayús + arrastre para desplazar. La diana recupera la vista general.","copy");
            Text(box,"El atlas y el cuerpo proceden de ejemplares distintos. El encaje en la cabeza es aproximado. A la derecha se conserva la escala de FlyWire. En Neurona, elige una conexión para ver los contactos amarillos. Los lados siguen las anotaciones de Schlegel.","copy");
            Text(box,"Espacio  ·  pausa      R  ·  reinicia      F  ·  busca      Esc  ·  vuelve","small quiet");
            Text(box,"T  ·  presentación      E  ·  cambiar de estilo      G  ·  gráficas","small quiet");
            Box(box,"rule");
            var row=Box(box,"row");
            ActionButton(row,"FlyWire",()=>Application.OpenURL("https://codex.flywire.ai/?dataset=fafb"),"link");
            ActionButton(row,"Schlegel et al.",()=>Application.OpenURL("https://zenodo.org/records/10877326"),"link");
            ActionButton(row,"Modelo de Eon",()=>Application.OpenURL("https://github.com/eonsystemspbc/fly-brain"),"link");
            ActionButton(row,"Créditos",Credits,"link");
        }
        void Credits()
        {
            var box=Dialog("Fuentes y licencias");
            var scroll=new ScrollView(ScrollViewMode.Vertical);
            scroll.style.height=470;
            box.Add(scroll);
            string content=System.IO.File.ReadAllText(System.IO.Path.Combine(Application.streamingAssetsPath,"Credits.txt"));
            foreach(string line in content.Replace("\r","").Split('\n'))
            {
                var label=Text(scroll.contentContainer,line,"small");
                label.enableRichText=false;
                label.style.whiteSpace=WhiteSpace.Normal;
                label.style.marginBottom=3;
                label.style.marginRight=14;
            }
            Gap(box,12);
            ActionButton(box,"Volver a la guía",()=>{if(lab.Walking)WalkingGuide();else Guide();},"button-border");
        }
    }
}
