using System;
using System.Collections.Generic;
using UnityEngine;

// The source CT splits the thorax into two lateral meshes with an open
// midline. Stitch their two boundary loops at import, preserving every
// original position and face. The source mesh and all landmarks stay intact.
static class ThoraxSeam
{
    public static int[] Close(Vector3[] v,int[] indices)
    {
        var edges=new Dictionary<(int,int),(int from,int to,int uses)>();
        for(int k=0;k<indices.Length;k+=3)
        for(int j=0;j<3;j++)
        {
            int u=indices[k+j],w=indices[k+(j+1)%3];
            var pair=u<w?(u,w):(w,u);
            edges.TryGetValue(pair,out var e);
            edges[pair]=(u,w,e.uses+1);
        }
        var next=new Dictionary<int,int>();
        foreach(var e in edges.Values)if(e.uses==1)next[e.from]=e.to;
        var loops=new List<List<int>>();
        var seen=new HashSet<int>();
        foreach(int start in next.Keys)
        {
            if(seen.Contains(start))continue;
            var loop=new List<int>();
            int p=start;
            while(seen.Add(p) && next.TryGetValue(p,out int q)){loop.Add(p);p=q;}
            if(p==start && loop.Count>32)loops.Add(loop);
        }
        if(loops.Count==0)return indices;
        if(loops.Count!=2)throw new InvalidOperationException("Revisar los bordes del tórax");
        var a=loops[0];var b=loops[1];
        a.Reverse(); // Wind each new face opposite its shared border.
        int n=a.Count,m=b.Count;
        int Top(List<int> list)
        {
            int best=0;
            for(int i=1;i<list.Count;i++)if(v[list[i]].y>v[list[best]].y)best=i;
            return best;
        }
        int startA=Top(a),startB=Top(b);
        int A(int i)=>a[(startA+i)%n];
        int B(int j)=>b[(startB+j)%m];
        // Minimum total squared bridge length with monotone paths around
        // both rims. The loops have different numbers of vertices.
        var cost=new float[n+1,m+1];
        var left=new bool[n+1,m+1];
        for(int i=0;i<=n;i++)
        for(int j=0;j<=m;j++)
        {
            if(i==0 && j==0)continue;
            left[i,j]=j==0 || (i>0 && cost[i-1,j]<=cost[i,j-1]);
            cost[i,j]=(v[A(i)]-v[B(j)]).sqrMagnitude+(left[i,j]?cost[i-1,j]:cost[i,j-1]);
        }
        int x=n,y=m;
        var result=new List<int>(indices);
        float longest=0;
        while(x>0 || y>0)
        {
            longest=Mathf.Max(longest,Vector3.Distance(v[A(x)],v[B(y)]));
            if(left[x,y]){result.AddRange(new[]{A(x-1),A(x),B(y)});x--;}
            else {result.AddRange(new[]{A(x),B(y),B(y-1)});y--;}
        }
        Debug.Log($"Thorax seam: {n+m} triangles, longest bridge {longest:F4} mm");
        return result.ToArray();
    }
}
