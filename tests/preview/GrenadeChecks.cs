using CadDustLab;

static class GrenadeChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    public static void Run()
    {
        var scene=new Scene(File.ReadAllText("../../assets/scene.json"));
        var player=new Player(scene);
        var game=new Combat(scene,true);
        game.RestartRound(player);
        game.Handle(0x42); // B: open purchase menu
        game.Handle(0x39); // 9: grenade categories
        Check(game.Menu==9,"B-9 should open the grenade purchase menu");
        var menu=scene.Render(game.Time,player.Camera,game.Snapshot());
        Check(menu.Labels.Any(l=>l.Text.Contains("高爆手雷")),"The grenade menu must display a localized purchase choice");
        game.Handle(0x31); // HE grenade, $300
        Check(game.Money==15700&&!game.MenuOpen,"Buying HE should deduct $300 and close the menu");
        game.Handle(0x42);game.Handle(0x39);game.Handle(0x31);
        Check(game.Money==15700,"A second HE must not be purchased past the limit");
        game.CloseMenu();game.SelectSlot(4);
        Check(game.Snapshot().Notice.Contains("高爆手雷"),"Slot 4 should select the purchased HE grenade");
        foreach(var bot in game.Bots)bot.NextShot=1e9;
        for(int i=0;i<160;i++)game.Step(.02,player,new());
        int gunAmmo=game.Ammo;
        game.Step(.02,player,new(Fire:true));
        Check(game.Ammo==gunAmmo&&game.Snapshot().Notice.Contains("投掷"),"Throwing a grenade must not fire the selected gun");
        game.Step(.02,player,new(Fire:true));
        Check(game.Ammo==gunAmmo,"Holding fire after a throw must not fire the gun");
        game.Step(.02,player,new());game.Step(.02,player,new(Fire:true));
        Check(game.Ammo==gunAmmo-1,"The gun should work after releasing fire");

        var blastPlayer=new Player(scene);var blastGame=new Combat(scene);
        foreach(var bot in blastGame.Bots){bot.Health=0;bot.DeadAt=blastGame.Time;}
        blastGame.Handle(0x42);blastGame.Handle(0x39);blastGame.Handle(0x31);
        blastGame.SelectSlot(4);blastPlayer.Look(0,1000); // throw almost straight down
        blastGame.Step(.02,blastPlayer,new(Fire:true));
        for(int i=0;i<125;i++)blastGame.Step(.02,blastPlayer,new());
        Check(blastGame.Health<100,"A nearby HE blast must damage the player");

        var flashPlayer=new Player(scene);var flashGame=new Combat(scene);
        foreach(var bot in flashGame.Bots){bot.Health=0;bot.DeadAt=flashGame.Time;}
        flashGame.Handle(0x42);flashGame.Handle(0x39);flashGame.Handle(0x32);
        flashGame.SelectSlot(4);flashPlayer.Look(0,1000);
        flashGame.Step(.02,flashPlayer,new(Fire:true));
        for(int i=0;i<100;i++)flashGame.Step(.02,flashPlayer,new());
        var flashed=scene.Render(flashGame.Time,flashPlayer.Camera,flashGame.Snapshot());
        Check(flashed.Polygons.Any(p=>p.Color==0xffffff&&p.Points.Any(v=>v.X==-800&&v.Y==-450)),"A visible nearby flashbang must blind the player");
        for(int i=0;i<200;i++)flashGame.Step(.02,flashPlayer,new());
        Check(!flashGame.Snapshot().FlashBlinded,"Flash blindness must wear off");

        var smokePlayer=new Player(scene);var smokeGame=new Combat(scene);
        foreach(var bot in smokeGame.Bots){bot.Health=0;bot.DeadAt=1e9;}
        smokeGame.Handle(0x42);smokeGame.Handle(0x39);smokeGame.Handle(0x33);
        smokeGame.SelectSlot(4);smokePlayer.Look(0,1000);
        smokeGame.Step(.02,smokePlayer,new(Fire:true));
        for(int i=0;i<100;i++)smokeGame.Step(.02,smokePlayer,new());
        var smoky=scene.Render(smokeGame.Time,smokePlayer.Camera,smokeGame.Snapshot());
        Check(smoky.Polygons.Any(p=>p.FaceId==-14001),"A smoke grenade must create visible smoke");
        var enemy=smokeGame.Bots.First(b=>b.Enemy);
        enemy.Health=100;enemy.Eye=scene.GroundNear(smokePlayer.Eye+new V(0,100,0));enemy.NextShot=1e9;
        var toward=smokePlayer.Eye-enemy.Eye;enemy.Heading=Math.Atan2(toward.X,toward.Y);
        Check(scene.Trace(enemy.Eye,smokePlayer.Eye)>.999,"Smoke check needs a clear line of sight");
        smokeGame.Step(.06,smokePlayer,new());
        Check(enemy.TargetId!=-1,"Bots must not see the player through smoke");
        enemy.Health=0;enemy.DeadAt=1e9;
        for(int i=0;i<650;i++)smokeGame.Step(.02,smokePlayer,new());
        Check(smokeGame.Snapshot().Smoke.Length==0,"Smoke must dissipate after its lifetime");

        var exchange=new Combat(scene);
        Check(exchange.Buy(Combat.Catalog.First(w=>w.Id=="ak47")),"Setup must buy a rifle");
        exchange.Handle(0x42);exchange.Handle(0x39);exchange.Handle(0x31);exchange.SelectSlot(4);
        Check(!exchange.DropCurrent()&&exchange.Owns("ak47"),"Dropping a selected grenade must not discard the hidden gun");
        Check(exchange.Buy(Combat.Catalog.First(w=>w.Id=="scout"))&&exchange.Snapshot().SelectedGrenade<0,"Buying another gun must put away the selected grenade");
        Console.WriteLine("GRENADE CHECKS PASSED");
    }
}
