using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input.Touch;
using Microsoft.Xna.Framework.Audio;

namespace LastMechanic;

public sealed class Game1 : Game
{
    private readonly GraphicsDeviceManager graphics;
    private BasicEffect effect = null!;
    private SpriteBatch batch = null!;
    private Texture2D pixel = null!;
    private Texture2D icon = null!;
    private readonly Dictionary<Int3, Block> world = new();
    private VertexPositionColor[] worldVertices = Array.Empty<VertexPositionColor>();
    private short[] worldIndices = Array.Empty<short>();
    private readonly Dictionary<int, Vector2> touchStart = new();
    private Vector3 player = new(12.5f, 1f, 12.5f);
    private float yaw = 0.7f, pitch = -0.48f;
    private Vector2 move;
    private int scrap = 8, wood = 2, seeds = 4, day = 1;
    private float health = 100, stamina = 100, timeOfDay = 0.32f;
    private float weatherTimer = 75f, rainAmount = 0f;
    private Weather weather = Weather.Clear;
    private string toast = "WELCOME HOME, MECHANIC";
    private float toastTime = 4f;
    private bool minePressed, buildPressed, settingsOpen, inventoryOpen;
    private bool musicEnabled = true, soundEnabled = true, showHints = true;
    private float musicVolume = .42f, lookSensitivity = 1f;
    private SoundEffect? music;
    private SoundEffectInstance? musicInstance;
    private readonly Random random = new(73);
    private readonly List<RainDrop> rain = new();
    private const int Size = 32;
    private const float Speed = 4.5f;

    private static readonly Vector3[] Cube =
    {
        new(0,0,0), new(1,0,0), new(1,1,0), new(0,1,0),
        new(0,0,1), new(1,0,1), new(1,1,1), new(0,1,1)
    };
    private static readonly short[] Indices =
    {
        0,2,1, 0,3,2, 4,5,6, 4,6,7,
        0,1,5, 0,5,4, 3,7,6, 3,6,2,
        1,2,6, 1,6,5, 0,4,7, 0,7,3
    };

    public Game1()
    {
        graphics = new GraphicsDeviceManager(this);
        graphics.IsFullScreen = true;
        graphics.SupportedOrientations = DisplayOrientation.LandscapeLeft | DisplayOrientation.LandscapeRight;
        graphics.PreferredBackBufferWidth = 1280;
        graphics.PreferredBackBufferHeight = 720;
        Content.RootDirectory = "Content";
        IsMouseVisible = false;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0);
    }

    protected override void Initialize()
    {
        TouchPanel.EnabledGestures = GestureType.None;
        for (int i=0;i<180;i++) rain.Add(new RainDrop(random.Next(0,1280),random.Next(0,720),random.Next(8,18)));
        CreateWorld();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        effect = new BasicEffect(GraphicsDevice) { VertexColorEnabled = true, LightingEnabled = false };
        batch = new SpriteBatch(GraphicsDevice);
        pixel = new Texture2D(GraphicsDevice,1,1);
        pixel.SetData(new[]{Color.White});
        try
        {
            using Stream stream = TitleContainer.OpenStream("Content/ambient.wav");
            music = SoundEffect.FromStream(stream);
            musicInstance = music.CreateInstance();
            musicInstance.IsLooped = true;
            musicInstance.Volume = musicVolume;
            if (musicEnabled) musicInstance.Play();
        }
        catch { Notify("MUSIC FILE NOT FOUND - GAMEPLAY STILL WORKS"); }
    }

    private void CreateWorld()
    {
        world.Clear();
        for(int x=0;x<Size;x++)
        for(int z=0;z<Size;z++)
        {
            world[new Int3(x,0,z)] = Block.Dirt;
            world[new Int3(x,1,z)] = Block.Grass;
        }
        // Workshop footprint / walls.
        for(int x=4;x<=9;x++)
        for(int z=4;z<=9;z++)
            if(x==4||x==9||z==4||z==9) world[new Int3(x,2,z)] = Block.Rust;
        for(int x=5;x<9;x++) world[new Int3(x,2,4)] = Block.Rust;
        world.Remove(new Int3(7,2,4)); // doorway
        // road and ruins
        for(int x=10;x<23;x++) world[new Int3(x,1,16)] = Block.Concrete;
        for(int i=0;i<24;i++)
        {
            int x=random.Next(2,Size-2), z=random.Next(2,Size-2);
            if(Vector2.Distance(new Vector2(x,z),new Vector2(13,13))>6)
                world[new Int3(x,2,z)] = (i%3==0)?Block.Crystal:(i%2==0?Block.Scrap:Block.Rock);
        }
        for(int i=0;i<14;i++) AddTree(random.Next(2,Size-2),random.Next(2,Size-2));
        // glowing power relay in the old yard
        world[new Int3(20,2,8)] = Block.Crystal;
        world[new Int3(20,3,8)] = Block.Crystal;
        RebuildWorldMesh();
    }

    private void RebuildWorldMesh()
    {
        var vertices = new List<VertexPositionColor>(world.Count * 8);
        var indices = new List<short>(world.Count * 36);
        foreach (var item in world)
        {
            short offset = (short)vertices.Count;
            Color color = BlockColor(item.Value);
            Vector3 origin = new(item.Key.X, item.Key.Y, item.Key.Z);
            for (int i = 0; i < Cube.Length; i++)
                vertices.Add(new VertexPositionColor(Cube[i] + origin, color));
            for (int i = 0; i < Indices.Length; i++)
                indices.Add((short)(offset + Indices[i]));
        }
        worldVertices = vertices.ToArray();
        worldIndices = indices.ToArray();
    }

    private void AddTree(int x,int z)
    {
        if(x<1||z<1||x>=Size-1||z>=Size-1) return;
        world[new Int3(x,2,z)] = Block.Wood;
        world[new Int3(x,3,z)] = Block.Wood;
        for(int dx=-1;dx<=1;dx++)
        for(int dz=-1;dz<=1;dz++)
            world[new Int3(x+dx,4,z+dz)] = Block.Leaves;
        world[new Int3(x,5,z)] = Block.Leaves;
    }

    protected override void Update(GameTime gameTime)
    {
        float dt=(float)gameTime.ElapsedGameTime.TotalSeconds;
        ReadTouches();
        if(!settingsOpen && !inventoryOpen)
        {
            Vector3 f=new(MathF.Sin(yaw),0,MathF.Cos(yaw));
            Vector3 r=new(f.Z,0,-f.X);
            Vector3 v=r*move.X+f*move.Y;
            if(v.LengthSquared()>1)v.Normalize();
            player += v*Speed*dt;
            player.X=MathHelper.Clamp(player.X,1,Size-2);
            player.Z=MathHelper.Clamp(player.Z,1,Size-2);
            if(v.LengthSquared()>.01f) stamina=Math.Max(0,stamina-5*dt);
            else stamina=Math.Min(100,stamina+9*dt);
        }

        timeOfDay += dt/360f;
        if(timeOfDay>=1){timeOfDay=0;day++;Notify($"DAY {day}");}
        weatherTimer-=dt;
        if(weatherTimer<=0)
        {
            weatherTimer=random.Next(55,105);
            weather=(Weather)random.Next(0,3);
            rainAmount=weather==Weather.Rain?1f:0f;
            Notify(weather switch{Weather.Rain=>"RAIN FRONT MOVING IN",Weather.Fog=>"THICK FOG",_=>"SKIES CLEARING"});
        }
        UpdateRain(dt);
        if(musicInstance!=null)
        {
            musicInstance.Volume=musicEnabled?musicVolume:0;
            if(musicEnabled && musicInstance.State==SoundState.Stopped) musicInstance.Play();
            if(!musicEnabled && musicInstance.State==SoundState.Playing) musicInstance.Pause();
        }
        toastTime=Math.Max(0,toastTime-dt);
        base.Update(gameTime);
    }

    private void ReadTouches()
    {
        move=Vector2.Zero;
        bool mineNow=false,buildNow=false;
        int w=GraphicsDevice.Viewport.Width,h=GraphicsDevice.Viewport.Height;
        float s=Math.Min(w/960f,h/540f);
        Vector2 joy=new(104*s,h-112*s);
        Rectangle mine=new(w-(int)(140*s),h-(int)(118*s),(int)(112*s),(int)(92*s));
        Rectangle build=new(w-(int)(278*s),h-(int)(92*s),(int)(102*s),(int)(70*s));
        Rectangle menu=new(w-(int)(64*s),(int)(14*s),(int)(48*s),(int)(42*s));
        Rectangle bag=new(w-(int)(124*s),(int)(14*s),(int)(48*s),(int)(42*s));
        foreach(TouchLocation t in TouchPanel.GetState())
        {
            if(t.State==TouchLocationState.Released){touchStart.Remove(t.Id);continue;}
            Vector2 p=t.Position;
            if(!touchStart.ContainsKey(t.Id)) touchStart[t.Id]=p;
            if(settingsOpen)
            {
                if(menu.Contains((int)p.X,(int)p.Y) ||
                   (p.Y>h*.68f && p.Y<h*.79f && p.X>w*.3f && p.X<w*.7f))
                    settingsOpen=false;
                else if(p.Y>h*.55f && p.Y<h*.66f && p.X>w*.3f && p.X<w*.7f)
                {
                    lookSensitivity += .25f;
                    if(lookSensitivity>1.75f) lookSensitivity=.5f;
                    Notify("LOOK SENSITIVITY "+lookSensitivity.ToString("0.00"));
                }
                else if(p.Y>h*.44f && p.Y<h*.54f && p.X>w*.3f && p.X<w*.7f)
                    soundEnabled=!soundEnabled;
                else if(p.Y>h*.32f && p.Y<h*.43f && p.X>w*.3f && p.X<w*.7f)
                    musicEnabled=!musicEnabled;
                touchStart[t.Id]=p;
                continue;
            }
            if(inventoryOpen)
            {
                if(p.X>w*.7f||p.Y>h*.75f) inventoryOpen=false;
                continue;
            }
            if(menu.Contains((int)p.X,(int)p.Y)){settingsOpen=true;continue;}
            if(bag.Contains((int)p.X,(int)p.Y)){inventoryOpen=true;continue;}
            if(p.X<w*.42f && p.Y>h*.38f)
            {
                Vector2 d=p-joy;float radius=72*s;
                if(d.Length()>radius)d.Normalize();
                move=new Vector2(d.X,-d.Y);
            }
            else if(p.X>w*.43f && p.Y<h*.82f)
            {
                Vector2 delta=p-touchStart[t.Id];
                yaw-=delta.X*.004f*lookSensitivity;
                touchStart[t.Id]=p;
            }
            if(mine.Contains((int)p.X,(int)p.Y))mineNow=true;
            if(build.Contains((int)p.X,(int)p.Y))buildNow=true;
        }
        if(mineNow&&!minePressed)Mine();
        if(buildNow&&!buildPressed)Build();
        minePressed=mineNow;buildPressed=buildNow;
    }

    private void Mine()
    {
        Int3? best=null;float dist=3.8f;
        foreach(var p in world)
        {
            if(p.Value is Block.Grass or Block.Dirt or Block.Concrete)continue;
            float d=Vector3.Distance(new Vector3(p.Key.X+.5f,p.Key.Y+.5f,p.Key.Z+.5f),player+new Vector3(0,.7f,0));
            if(d<dist){dist=d;best=p.Key;}
        }
        if(best==null){Notify("NO RESOURCE IN REACH");return;}
        Block b=world[best.Value];world.Remove(best.Value);
        RebuildWorldMesh();
        if(b==Block.Wood||b==Block.Leaves)wood++;
        else if(b==Block.Crystal)scrap+=3;
        else scrap+=2;
        Notify(b==Block.Crystal?"+3 ENERGY SCRAP":b==Block.Wood?"+1 WOOD":"+2 SCRAP");
    }

    private void Build()
    {
        if(scrap<2){Notify("NEED 2 SCRAP");return;}
        Vector3 f=new(MathF.Sin(yaw),0,MathF.Cos(yaw));
        Vector3 p=player+f*2.4f;
        Int3 key=new((int)MathF.Round(p.X),1,(int)MathF.Round(p.Z));
        if(key.X<0||key.Z<0||key.X>=Size||key.Z>=Size||world.ContainsKey(key)){Notify("SPACE BLOCKED");return;}
        world[key]=Block.Rust;RebuildWorldMesh();scrap-=2;Notify("SCRAP BLOCK PLACED");
    }

    private void UpdateRain(float dt)
    {
        if(weather!=Weather.Rain)return;
        for(int i=0;i<rain.Count;i++)
        {
            RainDrop d=rain[i];d.Y+=d.Speed*dt;d.X-=d.Speed*.22f*dt;
            if(d.Y>GraphicsDevice.Viewport.Height){d.Y=-10;d.X=random.Next(0,GraphicsDevice.Viewport.Width);}
            rain[i]=d;
        }
    }

    private void Notify(string msg){toast=msg;toastTime=2.6f;}

    protected override void Draw(GameTime gameTime)
    {
        int w=GraphicsDevice.Viewport.Width,h=GraphicsDevice.Viewport.Height;
        float daylight=.35f+.65f*(.5f+.5f*MathF.Sin(timeOfDay*MathHelper.TwoPi-MathHelper.PiOver2));
        Color sky=Color.Lerp(new Color(17,24,44),new Color(237,132,76),daylight);
        if(weather==Weather.Fog)sky=Color.Lerp(sky,new Color(145,157,166),.55f);
        GraphicsDevice.Clear(sky);
        GraphicsDevice.DepthStencilState=DepthStencilState.Default;
        GraphicsDevice.RasterizerState=RasterizerState.CullNone;

        Vector3 target=player+new Vector3(0,.8f,0);
        Vector3 camera=target+new Vector3(MathF.Sin(yaw)*10,6.1f,MathF.Cos(yaw)*10);
        effect.View=Matrix.CreateLookAt(camera,target,Vector3.Up);
        effect.Projection=Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(58),w/(float)h,.1f,140f);

        // distant ruined skyline
        for(int i=0;i<9;i++)
        {
            float x=1+i*3.5f;
            DrawCube(new Vector3(x,1,29),new Color(48,55,72),new Vector3(1.6f,5+(i%4)*2,1.8f));
            DrawCube(new Vector3(x,3+(i%3)*2,28.2f),new Color(238,103,50),new Vector3(.16f,.16f,.16f));
        }
        DrawWorldMesh();
        DrawHero();
        DrawHud(w,h);
        base.Draw(gameTime);
    }

    private void DrawHero()
    {
        DrawCube(player+new Vector3(0,.48f,0),new Color(40,47,59),new Vector3(.62f,.72f,.42f));
        DrawCube(player+new Vector3(0,1.12f,0),new Color(221,184,151),new Vector3(.43f,.43f,.43f));
        DrawCube(player+new Vector3(0,.91f,.235f),new Color(246,112,42),new Vector3(.38f,.14f,.10f));
        DrawCube(player+new Vector3(.23f,.55f,-.19f),new Color(30,218,235),new Vector3(.13f,.19f,.10f));
        DrawCube(player+new Vector3(-.36f,.42f,0),new Color(96,65,46),new Vector3(.16f,.48f,.19f));
        DrawCube(player+new Vector3(.36f,.42f,0),new Color(96,65,46),new Vector3(.16f,.48f,.19f));
        DrawCube(player+new Vector3(-.17f,-.03f,0),new Color(26,30,38),new Vector3(.22f,.28f,.25f));
        DrawCube(player+new Vector3(.17f,-.03f,0),new Color(26,30,38),new Vector3(.22f,.28f,.25f));
    }

    private void DrawWorldMesh()
    {
        if (worldVertices.Length == 0 || worldIndices.Length == 0) return;
        effect.World = Matrix.Identity;
        foreach (EffectPass pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            GraphicsDevice.DrawUserIndexedPrimitives(
                PrimitiveType.TriangleList, worldVertices, 0, worldVertices.Length,
                worldIndices, 0, worldIndices.Length / 3);
        }
    }

    private void DrawCube(Vector3 p,Color c,Vector3 scale)
    {
        var v=new VertexPositionColor[8];
        for(int i=0;i<8;i++)v[i]=new VertexPositionColor(Cube[i],c);
        effect.World=Matrix.CreateScale(scale)*Matrix.CreateTranslation(p);
        foreach(EffectPass pass in effect.CurrentTechnique.Passes)
        {pass.Apply();GraphicsDevice.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,v,0,8,Indices,0,12);}
    }

    private static Color BlockColor(Block b)=>b switch
    {
        Block.Grass=>new Color(83,151,83),Block.Dirt=>new Color(105,75,58),
        Block.Rust=>new Color(194,82,43),Block.Scrap=>new Color(74,185,204),
        Block.Rock=>new Color(111,121,137),Block.Wood=>new Color(116,76,48),
        Block.Leaves=>new Color(53,121,78),Block.Concrete=>new Color(83,91,103),
        Block.Crystal=>new Color(48,225,238),_=>Color.Magenta
    };

    private void DrawHud(int w,int h)
    {
        float s=Math.Min(w/960f,h/540f);
        batch.Begin(samplerState:SamplerState.PointClamp);
        batch.Draw(pixel,new Rectangle(0,0,w,(int)(58*s)),new Color(7,13,23,220));
        Bar(18,14,125,8,new Color(49,58,68),new Color(55,205,130),s);
        Bar(18,29,125,7,new Color(49,58,68),new Color(244,145,54),s);
        Bar(18,43,125,5,new Color(49,58,68),new Color(62,183,220),s);

        // Top-right menu and inventory buttons.
        Pad(w-65*s,12*s,50*s,40*s,new Color(56,81,104,235));
        Pad(w-125*s,12*s,50*s,40*s,new Color(36,139,156,235));
        Text("MENU",w-62*s,26*s,1.35f*s,new Color(245,245,245));
        Text("BAG",w-119*s,26*s,1.35f*s,new Color(245,245,245));
        Text("DAY "+day,w/2-18*s,20*s,1.35f*s,Color.White);

        // Movement pad and action pads.
        float r=76*s;Vector2 c=new(105*s,h-112*s);
        Pad(c.X-r,c.Y-r,r*2,r*2,new Color(25,39,55,150));
        Pad(c.X-23*s,c.Y-23*s,46*s,46*s,new Color(175,193,204,190));
        Pad(w-140*s,h-118*s,112*s,92*s,new Color(202,77,43,230));
        Pad(w-278*s,h-92*s,102*s,70*s,new Color(33,160,185,230));
        Text("MINE",w-121*s,h-78*s,2*s,Color.White);
        Text("BUILD",w-263*s,h-66*s,1.7f*s,Color.White);
        Text("SCRAP "+scrap,w-230*s,68*s,1.5f*s,new Color(95,225,236));
        Text("WOOD "+wood,w-230*s,88*s,1.5f*s,new Color(220,178,123));
        Text(weather.ToString().ToUpperInvariant(),w/2-30*s,48*s,1.25f*s,Color.White);

        // weather indicator and status chips
        Color weatherColor=weather==Weather.Rain?new Color(74,169,224):weather==Weather.Fog?new Color(178,190,195):new Color(250,190,92);
        Pad(w/2-48*s,12*s,96*s,28*s,weatherColor*0.85f);
        if(weather==Weather.Rain)
            foreach(RainDrop d in rain)batch.Draw(pixel,new Rectangle((int)d.X,(int)d.Y,2,(int)d.Speed),new Color(130,196,235,180));
        if(settingsOpen)DrawSettings(w,h,s);
        if(inventoryOpen)DrawInventory(w,h,s);
        if(toastTime>0)
        {
            Pad(w/2-155*s,66*s,310*s,34*s,new Color(7,13,22,220));
            Text(toast,w/2-145*s,77*s,1.35f*s,Color.White);
        }
        batch.End();
    }

    private void DrawSettings(int w,int h,float s)
    {
        batch.Draw(pixel,new Rectangle((int)(w*.25f),(int)(h*.12f),(int)(w*.5f),(int)(h*.76f)),new Color(8,15,27,245));
        Pad(w*.29f,h*.2f,w*.42f,42*s,new Color(33,65,82));
        Text("SETTINGS",w*.43f,h*.22f,2*s,Color.White);
        Pad(w*.32f,h*.34f,w*.36f,36*s,musicEnabled?new Color(42,153,115):new Color(95,75,75));
        Text(musicEnabled?"MUSIC ON":"MUSIC OFF",w*.43f,h*.36f,1.8f*s,Color.White);
        Pad(w*.32f,h*.45f,w*.36f,36*s,soundEnabled?new Color(42,153,115):new Color(95,75,75));
        Text(soundEnabled?"SFX ON":"SFX OFF",w*.44f,h*.47f,1.8f*s,Color.White);
        Pad(w*.32f,h*.56f,w*.36f,36*s,new Color(40,100,135));
        Text("LOOK SENSITIVITY",w*.39f,h*.58f,1.35f*s,Color.White);
        Pad(w*.32f,h*.69f,w*.36f,36*s,new Color(171,78,49));
        Text("BACK",w*.46f,h*.71f,1.8f*s,Color.White);
    }

    private void DrawInventory(int w,int h,float s)
    {
        batch.Draw(pixel,new Rectangle((int)(w*.2f),(int)(h*.16f),(int)(w*.6f),(int)(h*.68f)),new Color(8,15,27,240));
        Text("INVENTORY",w*.43f,h*.2f,2*s,Color.White);
        for(int i=0;i<8;i++)
        {
            float x=w*.24f+(i%4)*78*s,y=h*.3f+(i/4)*78*s;
            Pad(x,y,62*s,62*s,new Color(50+i*8,75+i*5,91+i*4));
            string[] labels={"SCR","WOD","SEED","CORE","TOOL","FOOD","KEY","?"};
            Text(labels[i],x+9*s,y+24*s,1.3f*s,Color.White);
        }
        Text("SCRAP "+scrap+"  WOOD "+wood+"  SEEDS "+seeds,w*.32f,h*.73f,1.6f*s,Color.White);
    }

    private static readonly Dictionary<char,string[]> Glyphs = new()
    {
        ['A']=new[]{"010","101","111","101","101"},['B']=new[]{"110","101","110","101","110"},
        ['C']=new[]{"011","100","100","100","011"},['D']=new[]{"110","101","101","101","110"},
        ['E']=new[]{"111","100","110","100","111"},['F']=new[]{"111","100","110","100","100"},
        ['G']=new[]{"011","100","101","101","011"},['H']=new[]{"101","101","111","101","101"},
        ['I']=new[]{"111","010","010","010","111"},['J']=new[]{"001","001","001","101","010"},
        ['K']=new[]{"101","101","110","101","101"},['L']=new[]{"100","100","100","100","111"},
        ['M']=new[]{"101","111","111","101","101"},['N']=new[]{"101","111","111","111","101"},
        ['O']=new[]{"010","101","101","101","010"},['P']=new[]{"110","101","110","100","100"},
        ['Q']=new[]{"010","101","101","111","011"},['R']=new[]{"110","101","110","101","101"},
        ['S']=new[]{"011","100","010","001","110"},['T']=new[]{"111","010","010","010","010"},
        ['U']=new[]{"101","101","101","101","111"},['V']=new[]{"101","101","101","101","010"},
        ['W']=new[]{"101","101","111","111","101"},['X']=new[]{"101","101","010","101","101"},
        ['Y']=new[]{"101","101","010","010","010"},['Z']=new[]{"111","001","010","100","111"},
        ['0']=new[]{"111","101","101","101","111"},['1']=new[]{"010","110","010","010","111"},
        ['2']=new[]{"110","001","010","100","111"},['3']=new[]{"110","001","010","001","110"},
        ['4']=new[]{"101","101","111","001","001"},['5']=new[]{"111","100","110","001","110"},
        ['6']=new[]{"011","100","110","101","010"},['7']=new[]{"111","001","010","010","010"},
        ['8']=new[]{"010","101","010","101","010"},['9']=new[]{"010","101","011","001","110"},
        ['+']=new[]{"000","010","111","010","000"},['-']=new[]{"000","000","111","000","000"},
        [':']=new[]{"000","010","000","010","000"},['/']=new[]{"001","001","010","100","100"},
        ['?']=new[]{"110","001","010","000","010"},[' ']=new[]{"000","000","000","000","000"}
    };

    private void Text(string value,float x,float y,float scale,Color color)
    {
        float cursor=x;
        foreach(char raw in value)
        {
            char ch=char.ToUpperInvariant(raw);
            if(!Glyphs.TryGetValue(ch,out string[]? rows)){cursor+=4*scale;continue;}
            for(int row=0;row<5;row++)
            for(int col=0;col<3;col++)
                if(rows[row][col]=='1')
                    batch.Draw(pixel,new Rectangle((int)(cursor+col*scale),(int)(y+row*scale),
                        Math.Max(1,(int)scale),Math.Max(1,(int)scale)),color);
            cursor+=4*scale;
        }
    }

    private void Bar(int x,int y,int width,int height,Color back,Color fill,float s)
    {
        batch.Draw(pixel,new Rectangle((int)(x*s),(int)(y*s),(int)(width*s),(int)(height*s)),back);
        batch.Draw(pixel,new Rectangle((int)(x*s),(int)(y*s),(int)(width*s*.72f),(int)(height*s)),fill);
    }
    private void Pad(float x,float y,float width,float height,Color color)
    {
        batch.Draw(pixel,new Rectangle((int)x,(int)y,Math.Max(1,(int)width),Math.Max(1,(int)height)),color);
        batch.Draw(pixel,new Rectangle((int)x+4,(int)y+4,Math.Max(1,(int)width-8),3),Color.White*.4f);
    }

    protected override void UnloadContent()
    {
        musicInstance?.Stop();musicInstance?.Dispose();music?.Dispose();
        effect?.Dispose();pixel?.Dispose();icon?.Dispose();
        base.UnloadContent();
    }

    private enum Block{Grass,Dirt,Rust,Scrap,Rock,Wood,Leaves,Concrete,Crystal}
    private enum Weather{Clear,Rain,Fog}
    private struct RainDrop{public float X,Y,Speed;public RainDrop(float x,float y,float s){X=x;Y=y;Speed=s;}}
    private readonly record struct Int3(int X,int Y,int Z);
}
