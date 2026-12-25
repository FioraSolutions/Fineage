class a_u005_a extends Emitter;

defaultproperties
{
     Begin Object Class=SpriteEmitter Name=SpriteEmitter1
         UseDirectionAs=PTDU_Normal
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=0.000000)
         ColorScale(1)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=1.000000)
         FadeOutStartTime=1.600000
         FadeOut=True
         MaxParticles=2
         Name="SpriteEmitter1"
         StartLocationOffset=(X=0.000000,Y=0.000000,Z=3.000000)
         StartLocationRange=(X=(Min=0.000000,Max=0.000000),Y=(Min=0.000000,Max=0.000000),Z=(Min=0.000000,Max=1.000000))
         UseSizeScale=True
         UseRegularSizeScale=False
         SizeScale(0)=(RelativeSize=0.200000,RelativeTime=0.000000)
         SizeScale(1)=(RelativeSize=1.000000,RelativeTime=0.070000)
         SizeScale(2)=(RelativeSize=1.200000,RelativeTime=0.400000)
         SizeScale(3)=(RelativeSize=1.300000,RelativeTime=1.000000)
         StartSizeRange=(X=(Min=8.000000,Max=8.000000),Y=(Min=8.000000,Max=8.000000),Z=(Min=8.000000,Max=8.000000))
         UniformSize=True
         InitialParticlesPerSecond=1.000000
         AutomaticInitialSpawning=False
         DrawStyle=PTDS_Darken
         Texture=Texture'LineageEffectsTextures.Particles2.fx_m_t1017'
         TextureUSubdivisions=2
         TextureVSubdivisions=2
         BlendBetweenSubdivisions=True
         SubdivisionEnd=4
         LifetimeRange=(Min=2.000000,Max=2.000000)
     End Object
     Emitters(0)=SpriteEmitter'SpriteEmitter1'
     Begin Object Class=MeshEmitter Name=MeshEmitter1
         StaticMesh=StaticMesh'LineageEffectsStaticmeshes.Etc.Mhold_glow'
         UseMeshBlendMode=False
         RenderTwoSided=True
         UseColorScale=True
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=0.000000)
         ColorScale(1)=(Color=(B=175,G=175,R=175,A=255),RelativeTime=0.485714)
         ColorScale(2)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=1.000000)
         ColorScaleRepeats=3.000000
         Opacity=0.800000
         FadeOutStartTime=4.000000
         MaxParticles=1
         Name="MeshEmitter2"
         StartLocationOffset=(X=0.000000,Y=0.000000,Z=2.500000)
         UseSizeScale=True
         UseRegularSizeScale=False
         SizeScale(0)=(RelativeSize=1.000000,RelativeTime=0.000000)
         SizeScale(1)=(RelativeSize=1.000000,RelativeTime=0.160000)
         SizeScale(2)=(RelativeSize=1.050000,RelativeTime=0.260000)
         SizeScale(3)=(RelativeSize=1.000000,RelativeTime=0.700000)
         SizeScale(4)=(RelativeSize=1.000000,RelativeTime=1.000000)
         SizeScaleRepeats=3.000000
         StartSizeRange=(X=(Min=0.200000,Max=0.200000),Y=(Min=0.200000,Max=0.200000),Z=(Min=0.200000,Max=0.200000))
         InitialParticlesPerSecond=1000.000000
         AutomaticInitialSpawning=False
         DrawStyle=PTDS_Darken
     End Object
     Emitters(1)=MeshEmitter'MeshEmitter1'
     Begin Object Class=MeshEmitter Name=MeshEmitter0
         StaticMesh=StaticMesh'LineageEffectsStaticmeshes.Etc.Mhold_text'
         UseMeshBlendMode=False
         RenderTwoSided=True
         UseColorScale=True
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=0.000000)
         ColorScale(1)=(Color=(B=175,G=175,R=175,A=255),RelativeTime=0.485714)
         ColorScale(2)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=1.000000)
         ColorScaleRepeats=3.000000
         Opacity=0.600000
         FadeOutStartTime=4.000000
         MaxParticles=1
         Name="MeshEmitter0"
         StartLocationOffset=(X=0.000000,Y=0.000000,Z=2.500000)
         UseSizeScale=True
         UseRegularSizeScale=False
         SizeScale(0)=(RelativeSize=1.000000,RelativeTime=0.000000)
         SizeScale(1)=(RelativeSize=1.000000,RelativeTime=0.160000)
         SizeScale(2)=(RelativeSize=1.050000,RelativeTime=0.260000)
         SizeScale(3)=(RelativeSize=1.000000,RelativeTime=0.700000)
         SizeScale(4)=(RelativeSize=1.000000,RelativeTime=1.000000)
         SizeScaleRepeats=3.000000
         StartSizeRange=(X=(Min=0.200000,Max=0.200000),Y=(Min=0.200000,Max=0.200000),Z=(Min=0.200000,Max=0.200000))
         InitialParticlesPerSecond=1000.000000
         AutomaticInitialSpawning=False
     End Object
     Emitters(2)=MeshEmitter'MeshEmitter0'
     AutoDestroy=True
     bRotEmitter=True
     RotPerSecond=(Pitch=0,Yaw=1500,Roll=0)
     bNoDelete=False
     bDirectional=True
}
[write_lineageeffect_uc] done ok=1 fail=0
