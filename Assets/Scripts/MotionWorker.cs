using System;
using System.Threading;

namespace FlyLab
{
    internal sealed partial class Embodiment
    {
        // Exactly one due interval can be in flight. The worker touches
        // only the native state. Unity reads the preceding published frame.
        readonly AutoResetEvent request=new(false);
        readonly ManualResetEventSlim finished=new(false,0);
        Thread worker;
        volatile bool shutdown;
        bool inFlight;
        int computed,probeNeuron;
        IntPtr events;
        double previousVoltage;
        Exception failed;
        void Work()
        {
            while(true)
            {
                request.WaitOne();
                if(shutdown)return;
                try
                {
                    computed=fb_next(handle,out events);
                    if(computed<0)failed=new InvalidOperationException(Failure());
                }
                catch(Exception e){failed=e;}
                finally{finished.Set();}
            }
        }
        internal double? ProbeVoltage(int neuron)
        {
            if(!inFlight)return brain.Voltage(neuron);
            return neuron==probeNeuron?previousVoltage:(double?)null;
        }
        internal void Finish(bool publish=true)
        {
            if(!inFlight)return;
            finished.Wait();
            inFlight=false;
            if(!publish)return;
            if(failed!=null)throw failed;
            Publish(computed,events);
        }
        internal void RealTime(ref double budget)
        {
            if(inFlight && finished.IsSet)Finish();
            if(!inFlight && budget>=Tick)
            {
                if(worker==null)
                {
                    worker=new Thread(Work){IsBackground=true,Name="FlyLab • MuJoCo + LIF"};
                    worker.Start();
                }
                probeNeuron=lab.view.Neuron;
                previousVoltage=brain.Voltage(probeNeuron);
                failed=null;
                finished.Reset();
                inFlight=true;
                budget-=Tick;
                request.Set();
            }
            // If hardware falls behind, slow virtual time instead of
            // dropping neural events or advancing the body without them.
            budget=Math.Min(budget,Tick*2);
            float phase=(float)(budget/Tick)+(inFlight?1:0);
            Scene.Present(Math.Max(0,phase-.45f));
        }
        void StopWorker()
        {
            Finish(false);
            shutdown=true;
            if(worker!=null){request.Set();worker.Join();worker=null;}
            request.Dispose();finished.Dispose();
        }
    }
}
