namespace CadDustLab;

public sealed record GrenadeView(V Position,int Type);
public sealed record SmokeView(V Position,double Radius,double EndsAt);

public sealed partial class Combat
{
    private sealed class GrenadeBody
    {
        internal int Type;
        internal V Position,Velocity;
        internal double ExplodeAt;
        internal bool Resting;
    }
    private readonly int[] grenades=new int[3];
    private readonly List<GrenadeBody> grenadeBodies=new();
    private readonly List<SmokeView> smokeClouds=new();
    private int selectedGrenade=-1;
    private bool suppressFireUntilRelease;
    private double flashUntil;
    internal static readonly int[] GrenadePrices={300,200,300};
    internal static readonly int[] GrenadeLimits={1,2,1};
    internal static readonly string[] GrenadeRussian={"Осколочная граната","Световая граната","Дымовая граната"};
    internal static readonly string[] GrenadeEnglish={"HE grenade","Flashbang","Smoke grenade"};
    internal static readonly string[] GrenadeChinese={"高爆手雷","闪光弹","烟雾弹"};

    private bool BuyGrenade(int type)
    {
        if(grenades[type]>=GrenadeLimits[type])
        {Show("Достигнут лимит гранат","Grenade limit reached","已达到手雷携带上限");return false;}
        int price=GrenadePrices[type];
        if(!Spend(price))return false;
        grenades[type]++;
        Show($"Куплено: {GrenadeRussian[type]} за {price} $",$"Bought {GrenadeEnglish[type]} for ${price}",$"已购买{GrenadeChinese[type]}，花费 ${price}");
        return true;
    }

    private void SelectGrenade()
    {
        for(int i=1;i<=grenades.Length;i++)
        {
            int index=(selectedGrenade+i)%grenades.Length;
            if(grenades[index]<=0)continue;
            selectedGrenade=index;Scoped=false;
            Show("4 — "+GrenadeRussian[index],"4 — "+GrenadeEnglish[index],"4 — "+GrenadeChinese[index]);
            return;
        }
        selectedGrenade=-1;
        Show("4 — Гранат пока нет","4 — No grenades available","4 — 暂无手雷");
    }

    private void ThrowGrenade(CameraPose camera)
    {
        int type=selectedGrenade;
        if(type<0||grenades[type]<=0)return;
        grenades[type]--;selectedGrenade=-1;suppressFireUntilRelease=true;
        var direction=new V(Math.Sin(camera.Yaw)*Math.Cos(camera.Pitch),Math.Cos(camera.Yaw)*Math.Cos(camera.Pitch),Math.Sin(camera.Pitch));
        var start=camera.Eye+direction*12;
        if(scene.Trace(camera.Eye,start)<.999)start=camera.Eye;
        grenadeBodies.Add(new GrenadeBody{Type=type,Position=start,Velocity=direction*600+new V(0,0,80),ExplodeAt=Time+1.6});
        Show("Граната брошена: "+GrenadeRussian[type],"Thrown: "+GrenadeEnglish[type],"已投掷："+GrenadeChinese[type]);
    }

    private void StepGrenades(double dt,Player player)
    {
        smokeClouds.RemoveAll(cloud=>Time>=cloud.EndsAt);
        foreach(var grenade in grenadeBodies.ToArray())
        {
            if(!grenade.Resting)
            {
                int steps=Math.Max(1,(int)Math.Ceiling(dt/.02));double step=dt/steps;
                for(int i=0;i<steps&&!grenade.Resting;i++)
                {
                    var from=grenade.Position;var to=from+grenade.Velocity*step+new V(0,0,-400*step*step);
                    double hit=scene.Trace(from,to);
                    if(hit<1)
                    {grenade.Position=from+(to-from)*Math.Max(0,hit-.001);grenade.Velocity=new();grenade.Resting=true;}
                    else {grenade.Position=to;grenade.Velocity+=new V(0,0,-800*step);}
                }
            }
            if(Time<grenade.ExplodeAt)continue;
            grenadeBodies.Remove(grenade);
            if(grenade.Type==2)
            {
                smokeClouds.Add(new SmokeView(grenade.Position+new V(0,0,60),180,Time+12));
                continue;
            }
            if(grenade.Type==1)
            {
                const double flashRadius=600;
                if(!Dead&&(player.Eye-grenade.Position).Length<flashRadius&&scene.Trace(grenade.Position,player.Eye)>.999)
                {
                    var toward=(grenade.Position-player.Eye).Unit;
                    var view=new V(Math.Sin(player.Yaw)*Math.Cos(player.Pitch),Math.Cos(player.Yaw)*Math.Cos(player.Pitch),Math.Sin(player.Pitch));
                    double facing=toward.Dot(view);
                    if(facing>-.3)flashUntil=Math.Max(flashUntil,Time+2.5*(1-(player.Eye-grenade.Position).Length/flashRadius));
                }
                foreach(var bot in Bots.Where(b=>b.Alive))
                    if((bot.Eye-grenade.Position).Length<flashRadius&&scene.Trace(grenade.Position,bot.Eye)>.999)
                        bot.BlindedUntil=Math.Max(bot.BlindedUntil,Time+2);
                continue;
            }
            if(grenade.Type!=0)continue;
            const double radius=300;
            double Distance(V eye)=> (eye-grenade.Position).Length;
            bool Visible(V eye)=>scene.Trace(grenade.Position,eye)>.999;
            if(!Dead&&Distance(player.Eye)<radius&&Visible(player.Eye))
                HurtPlayer((int)Math.Ceiling(115*(1-Distance(player.Eye)/radius)),player);
            foreach(var bot in Bots.Where(b=>b.Alive&&b.Enemy).ToArray())
            {
                double distance=Distance(bot.Eye);
                if(distance<radius&&Visible(bot.Eye))Damage(bot,115*(1-distance/radius),true,bot.Eye-new V(0,0,20));
            }
            AddImpact(new(grenade.Position,Time,false));
        }
    }

    private bool SmokeBlocks(V from,V to)
    {
        var delta=to-from;double lengthSquared=delta.Dot(delta);
        foreach(var smoke in smokeClouds)
        {
            double t=lengthSquared<1e-9?0:Compat.Clamp((smoke.Position-from).Dot(delta)/lengthSquared,0,1);
            if((from+delta*t-smoke.Position).Length<smoke.Radius)return true;
        }
        return false;
    }
}
