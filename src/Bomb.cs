namespace CadDustLab;

public enum BombState { Inactive,Carried,Dropped,Planted,Defused,Exploded }
public sealed record ExplosionView(V Position,double Time);

public sealed partial class Combat
{
    public BombState BombStatus {get;private set;}
    private int bombCarrier;
    private int bombDefuser=-1;
    private V bombPosition;
    private double bombProgress,bombExplodesAt;
    private ExplosionView? bombExplosion;

    private void ResetBomb()
    {
        BombStatus=BombMode?BombState.Carried:BombState.Inactive;
        bombCarrier=PlayerTeam==Team.T?0:Bots.FirstOrDefault(b=>!b.IsCt)?.Id??-1;
        bombProgress=0;bombDefuser=-1;bombExplodesAt=0;bombPosition=new();bombExplosion=null;
    }

    private bool AtBombSite(V eye)
        =>scene.BombSites.Any(site=>new V(eye.X-site.X,eye.Y-site.Y,0).Length<=220&&Math.Abs(eye.Z-site.Z)<150);

    private bool NearBomb(V eye)=>new V(eye.X-bombPosition.X,eye.Y-bombPosition.Y,0).Length<=85&&Math.Abs(eye.Z-bombPosition.Z)<120&&scene.Trace(eye,bombPosition+new V(0,0,8))>.999;

    private V? BotObjective(Bot bot,Player player)
    {
        if(BombMode&&BombStatus==BombState.Carried&&bot.Id==bombCarrier&&scene.BombSites.Length>0)
            return scene.BombSites.OrderBy(site=>(site-bot.Eye).Length).First();
        if(BombMode&&BombStatus==BombState.Dropped&&!bot.IsCt)return bombPosition+new V(0,0,64);
        if(BombMode&&BombStatus==BombState.Planted&&bot.IsCt)return bombPosition+new V(0,0,64);
        if(BotsFollowPlayer&&!bot.Enemy&&!Dead)return player.Eye;
        return null;
    }

    private bool BotUsingBomb(Bot bot)
        =>BombMode&&((BombStatus==BombState.Carried&&bot.Id==bombCarrier&&AtBombSite(bot.Eye))||
                     (BombStatus==BombState.Planted&&bot.IsCt&&NearBomb(bot.Eye)));

    private void PlantBomb(V eye,bool crouched)
    {
        BombStatus=BombState.Planted;bombPosition=eye-new V(0,0,crouched?30:64);bombExplodesAt=Time+35;bombProgress=0;bombDefuser=-1;
        Show("Бомба заложена","Bomb planted","炸弹已安放");
    }

    private void StepBomb(double dt,Player player,GameInput input)
    {
        if(!BombMode||!CanFight)return;
        if(BombStatus==BombState.Planted&&Time>=bombExplodesAt)
        {
            BombStatus=BombState.Exploded;bombExplosion=new(bombPosition,Time);
            var origin=bombPosition+new V(0,0,8);const double radius=700;
            if(!Dead&&(player.Eye-origin).Length<radius&&scene.Trace(origin,player.Eye)>.999)
                HurtPlayer((int)Math.Ceiling(500*(1-(player.Eye-origin).Length/radius)),player);
            foreach(var bot in Bots.Where(b=>b.Alive).ToArray())
            {
                double distance=(bot.Eye-origin).Length;
                if(distance<radius&&scene.Trace(origin,bot.Eye)>.999)Damage(bot,500*(1-distance/radius),false,bot.Eye-new V(0,0,20),environmental:true);
            }
            Show("Бомба взорвалась","Bomb exploded","炸弹已爆炸");FinishRound(player,true);return;
        }
        bool use=!Dead&&!MenuOpen&&!input.Fire&&!input.Jump&&Math.Abs(input.Forward)<.01&&Math.Abs(input.Strafe)<.01&&(input.UseHeld||input.Actions?.Contains(0x45)==true);
        if(BombStatus==BombState.Carried)
        {
            var carrier=bombCarrier==0?null:Bots.FirstOrDefault(b=>b.Id==bombCarrier);
            if((bombCarrier==0&&Dead)||(bombCarrier!=0&&(carrier is null||!carrier.Alive)))
            {
                var eye=carrier?.Eye??player.Eye;var floor=eye-new V(0,0,2048);
                double hit=scene.Trace(eye,floor);
                bombPosition=hit>0&&hit<1?eye+(floor-eye)*hit+new V(0,0,1.5):eye-new V(0,0,bombCarrier==0&&player.Crouched?30:64);
                BombStatus=BombState.Dropped;bombProgress=0;
                Show("Бомба выпала","Bomb dropped","炸弹已掉落");
            }
            else if(bombCarrier==0&&PlayerTeam==Team.T&&use&&AtBombSite(player.Eye))
            {bombProgress+=dt;if(bombProgress>=3)PlantBomb(player.Eye,player.Crouched);}
            else if(carrier is not null&&carrier.Alive&&Time>=carrier.BlindedUntil&&AtBombSite(carrier.Eye))
            {bombProgress+=dt;if(bombProgress>=3)PlantBomb(carrier.Eye,false);}
            else bombProgress=0;
        }
        if(BombStatus==BombState.Dropped)
        {
            if(PlayerTeam==Team.T&&use&&NearBomb(player.Eye))
            {bombCarrier=0;BombStatus=BombState.Carried;Show("Бомба подобрана","Bomb picked up","已拾取炸弹");}
            else if(Bots.FirstOrDefault(b=>!b.IsCt&&b.Alive&&NearBomb(b.Eye)) is { } pickup)
            {bombCarrier=pickup.Id;BombStatus=BombState.Carried;Show("Бот поднял бомбу","A bot picked up the bomb","机器人拾取了炸弹");}
        }
        if(BombStatus==BombState.Planted)
        {
            bool playerDefusing=PlayerTeam==Team.CT&&use&&NearBomb(player.Eye);
            int defuser=playerDefusing?0:Bots.Where(b=>b.IsCt&&b.Alive&&Time>=b.BlindedUntil&&NearBomb(b.Eye)).Select(b=>b.Id).DefaultIfEmpty(-1).First();
            if(defuser>=0)
            {
                if(defuser!=bombDefuser){bombDefuser=defuser;bombProgress=0;}
                bombProgress+=dt;
                if(bombProgress>=5)
                {BombStatus=BombState.Defused;Show("Бомба обезврежена","Bomb defused","炸弹已拆除");FinishRound(player,false);}
            }
            else {bombProgress=0;bombDefuser=-1;}
        }
    }
}
