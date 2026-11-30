using CadDustLab;

static class BombChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}

    public static void Run()
    {
        var scene=new Scene(File.ReadAllText("../../assets/scene.json"));
        var player=new Player(scene);var game=new Combat(scene,true);
        game.RestartRound(player);
        game.Step(.02,player,new(Actions:new[]{0x4f})); // O: toggle bomb mode
        Check(game.RoundNumber==2&&game.Snapshot().Notice.Contains("爆破模式"),"O must enable bomb mode and start a new round");
        var modeHud=scene.Render(game.Time,player.Camera,game.Snapshot());
        Check(modeHud.Labels.Any(l=>l.Text.Contains("C4")),"Bomb mode must explain the objective in the HUD");
        foreach(var bot in game.Bots)bot.NextShot=1e9;
        for(int i=0;i<160;i++)game.Step(.02,player,new());
        player.Place(scene,new V(1152,2640,128)); // Dust 2 A site
        for(int i=0;i<100;i++)game.Step(.02,player,new(Actions:new[]{0x45}));
        game.Step(.02,player,new());
        for(int i=0;i<60;i++)game.Step(.02,player,new(Actions:new[]{0x45}));
        Check(game.BombStatus==BombState.Carried,"Interrupting E must reset planting progress");
        game.Step(.02,player,new());
        for(int i=0;i<160;i++)game.Step(.02,player,new(Actions:new[]{0x45}));
        Check(game.Snapshot().Notice.Contains("炸弹已安放"),"Holding E at a bombsite must plant the bomb");
        foreach(var bot in game.Bots)
        {
            if(bot.IsCt)bot.BlindedUntil=1e9;else bot.Health=0;
        }
        var blastVictim=game.Bots.First(b=>b.IsCt);blastVictim.Eye=player.Eye;
        game.HurtPlayer(1000,player);game.Step(.02,player,new());
        Check(game.RoundResult.Length==0,"Eliminating the attackers after planting must not end the round early");
        for(int i=0;i<440;i++)game.Step(.08,player,new());
        Check(game.RoundResult=="恐怖分子获胜","An undiffused bomb must eventually win for T");
        Check(blastVictim.Health<100,"A C4 blast must damage a nearby defender");
        var explosionFrame=scene.Render(game.Time,new CameraPose(blastVictim.Eye,0,-1.2),game.Snapshot() with{Dead=false,Actors=Array.Empty<ActorView>()});
        Check(explosionFrame.Polygons.Any(p=>p.FaceId==-14003),"A C4 detonation must produce a visible explosion");

        var defender=new Player(scene);var defendGame=new Combat(scene,true);
        defendGame.RestartRound(defender);defendGame.ChangeTeam(Team.CT,defender);
        defendGame.Step(.02,defender,new(Actions:new[]{0x4f}));
        foreach(var bot in defendGame.Bots){bot.NextShot=1e9;if(bot.IsCt)bot.BlindedUntil=1e9;}
        for(int i=0;i<160;i++)defendGame.Step(.02,defender,new());
        defender.Place(scene,new V(-832,-704,204));
        var carrier=defendGame.Bots.First(b=>!b.IsCt);
        carrier.Eye=scene.GroundNear(new V(1152,2640,128));carrier.NextShot=1e9;
        for(int i=0;i<160;i++)defendGame.Step(.02,defender,new());
        Check(defendGame.BombStatus==BombState.Planted,"A T bot carrying C4 must plant at the bombsite");
        foreach(var bot in defendGame.Bots)bot.BlindedUntil=1e9;
        defender.Place(scene,carrier.Eye);
        for(int i=0;i<200;i++)defendGame.Step(.02,defender,new(Actions:new[]{0x45}));
        Check(defendGame.Snapshot().BombProgress>3.9,"The first defender must make progress");
        var replacement=defendGame.Bots.First(b=>b.IsCt);
        replacement.BlindedUntil=0;replacement.Eye=scene.GroundNear(carrier.Eye+new V(30,0,0));
        defendGame.Step(.02,defender,new());
        Check(defendGame.BombStatus==BombState.Planted&&defendGame.Snapshot().BombProgress<.1,"A new defuser must not inherit another defender's progress");
        replacement.BlindedUntil=1e9;
        for(int i=0;i<260;i++)defendGame.Step(.02,defender,new(Actions:new[]{0x45}));
        Check(defendGame.RoundResult=="反恐精英获胜","A CT holding E near the planted bomb must defuse it");

        var wallDefender=new Player(scene);var wallGame=new Combat(scene,true,bombMode:true);
        wallGame.RestartRound(wallDefender);wallGame.ChangeTeam(Team.CT,wallDefender);
        foreach(var bot in wallGame.Bots){bot.NextShot=1e9;if(bot.IsCt)bot.BlindedUntil=1e9;}
        for(int i=0;i<160;i++)wallGame.Step(.02,wallDefender,new());
        wallDefender.Place(scene,new V(-832,-704,204));
        var wallCarrier=wallGame.Bots.First(b=>!b.IsCt);
        wallCarrier.Eye=scene.GroundNear(new V(1224,2448,160.05));wallCarrier.NextShot=1e9;
        for(int i=0;i<160;i++)wallGame.Step(.02,wallDefender,new());
        Check(wallGame.BombStatus==BombState.Planted,"Wall test needs a planted bomb");
        foreach(var bot in wallGame.Bots)bot.BlindedUntil=1e9;
        wallDefender.Place(scene,new V(1296,2448,99.95));
        var bombTarget=wallGame.Snapshot().BombPosition+new V(0,0,8);
        Check(scene.Trace(wallDefender.Eye,bombTarget)<.95,"Wall test needs solid geometry between the defender and C4");
        for(int i=0;i<300;i++)wallGame.Step(.02,wallDefender,new(Actions:new[]{0x45}));
        Check(wallGame.BombStatus==BombState.Planted&&wallGame.RoundResult.Length==0,"A defender must not defuse through solid geometry");
        Console.WriteLine("BOMB CHECKS PASSED");
    }
}
