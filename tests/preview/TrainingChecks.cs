using CadDustLab;

static class TrainingChecks
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run()
    {
        const string path="../../assets/training-scene.json";
        Check(File.Exists(path),"The original training scene must be available");
        using var embedded=typeof(Scene).Assembly.GetManifestResourceStream("CadDustLab.training-scene.json");
        Check(embedded is not null,"The training scene must be embedded so the packaged game can load it");
        var scene=new Scene(File.ReadAllText(path),true);
        Check(scene.TerroristSpawns.Length>=5&&scene.CounterSpawns.Length>=5,"Both teams need five safe spawns");
        var player=new Player(scene);var initial=player.Eye;
        for(int i=0;i<100;i++)player.Move(scene,1,0,false,.02);
        Check((player.Eye-initial).Length>100,"A player must be able to walk across the arena");
        Check(!scene.CanOccupy(new V(650,0,64)),"The arena wall must block movement");
        Check(!scene.CanOccupy(new V(0,0,40)),"The floor must support the standing player");
        Check(scene.Navigation.Path(scene.TerroristSpawns[0],scene.CounterSpawns[0]).Count>0,"Bots need a path across the arena");
        var game=new Combat(scene,true);game.RestartRound(player);
        var frame=scene.Render(0,player.Camera,game.Snapshot());
        Check(frame.VisibleFaces>0,"The arena must render visible geometry");
        var overview=scene.Render(0,player.Camera,game.Snapshot() with{Dead=true,SpectatorMode=2,DeathCamera=false});
        Check(overview.Labels.Any(l=>l.Text.Contains("训练场")),"The training-map spectator view must describe the training arena");
        var bombGame=new Combat(scene,true,bombMode:true);bombGame.RestartRound(player);
        var siteView=scene.Render(0,new CameraPose(new V(-350,0,64),Math.PI/2,0),bombGame.Snapshot());
        Check(siteView.Labels.Any(l=>l.Text=="A")&&siteView.Labels.Any(l=>l.Text=="B"),"Visible bombsites must be marked A and B");
        foreach(var bot in bombGame.Bots)bot.BlindedUntil=1e9;
        for(int i=0;i<160;i++)bombGame.Step(.02,player,new());
        player.Place(scene,scene.BombSites[0]);
        for(int i=0;i<160;i++)bombGame.Step(.02,player,new(Actions:new[]{0x45}));
        Check(bombGame.BombStatus==BombState.Planted,"C4 must be plantable in the training arena");

        var airborne=new Player(scene);var dropGame=new Combat(scene,true,bombMode:true);dropGame.RestartRound(airborne);
        foreach(var bot in dropGame.Bots)bot.BlindedUntil=1e9;
        for(int i=0;i<160;i++)dropGame.Step(.02,airborne,new());
        for(int i=0;i<4;i++){airborne.Move(scene,0,0,false,.08,jump:i==0);dropGame.Step(.08,airborne,new());}
        Check(!airborne.Grounded&&airborne.Eye.Z>90,"The drop check needs an airborne C4 carrier");
        dropGame.HurtPlayer(1000,airborne);dropGame.Step(.02,airborne,new());
        Check(dropGame.BombStatus==BombState.Dropped&&Math.Abs(dropGame.Snapshot().BombPosition.Z)<2,"C4 dropped by an airborne carrier must fall to the floor");
        Console.WriteLine("TRAINING CHECKS PASSED");
    }
}
