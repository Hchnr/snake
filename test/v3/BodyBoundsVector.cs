using System;
using SnakeClub.Core;

// This golden was recorded with the pre-optimization combat implementation.
// Net10's seeded Random creates reproducible contacts, including radius edges.
public static class BodyBoundsVector
{
    public static string Compute()
    {
        ulong h=14695981039346656037UL; int hitCount=0, blockedCount=0;
        void Add(int x){unchecked{for(int k=0;k<4;k++){h^=(byte)(x>>(8*k));h*=1099511628211UL;}}}
        void Text(string s){Add(s.Length);foreach(char c in s)Add(c);}
        var r=new Random(4732);
        for(int c=0;c<10000;c++) {
         int n=2+r.Next(7); var f=new PveFixedFighter[n]; var p=new StrengthInputs[n];
         for(int i=0;i<n;i++){
          int x=r.Next(-90000,90001), y=r.Next(-90000,90001), len=r.Next(5,81), angle=r.Next(65536);
          if(i==0){x=0;y=0;len=16;angle=0;}
          if(i==1 && c%3!=0){x=-(1+r.Next(15))*900 + r.Next(-1200,1201);y=new[]{-1117,-1116,-1115,0,1115,1116,1117}[r.Next(7)];}
          f[i]=new PveFixedFighter(i==0?"you":"b"+i,new PveFixedMotion(x,y,angle,len));
          if(r.Next(12)==0)f[i].shieldTicks=4;
          p[i]=new StrengthInputs {basePower=100+r.Next(201),hardness=r.Next(301),speed=1000,baseSpeed=1000,randomFactor=1000,operationFactor=1000};
         }
         var combat=new StrengthBodyCombat();
         foreach(long t in new long[]{0,1,8}){
          var bites=combat.ResolveBuffered(t,f,p,true,c%2==0,c%5==0?"you":null); Add(bites.Count);hitCount+=bites.Count;
          foreach(var bite in bites){Text(bite.attacker);Text(bite.defender);Add(bite.segment);Add(bite.removed);Add(bite.attack);Add(bite.defense);Add(bite.point.x);Add(bite.point.y);}
          Add(combat.AllBlockedContacts.Count);blockedCount+=combat.AllBlockedContacts.Count;
          foreach(var b in combat.AllBlockedContacts){Text(b.attacker);Text(b.defender);Add(b.segment);Add(b.point.x);Add(b.point.y);Add(b.tangent.x);Add(b.tangent.y);Add((int)b.distanceSquared);Add((int)(b.distanceSquared>>32));}
          foreach(var a in f){Add(a.motion.Length);foreach(var pt in a.motion.Segments){Add(pt.x);Add(pt.y);}}
         }
        }
        return $"hash={h:x16} hits={hitCount} blocked={blockedCount}";
    }
}
