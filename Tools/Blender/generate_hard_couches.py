"""Explicit Blender background authoring. No live Editor or Blender scene is used.

Reuses the established upholstery/atlas/export primitives; every luxury design is
authored separately. Sources retain named editable parts and packed concept art.
Transport proportions: 2.24m width, <=1.12m depth, centred floor pivot, unit scale.
"""
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
authoring_source = (ROOT/'Tools/Blender/generate_medium_couches.py').read_text()
prefix = authoring_source[:authoring_source.index('def chesterfield():')]
prefix = prefix.replace("/Couch/Medium'", "/Couch/Hard'").replace("/Couches/Medium'", "/Couches/Hard'").replace("/Exports/MediumCouches'", "/Exports/HardCouches'").replace('MC_', 'HC_')
# Keep the same padded material atlas/UV layout; change the actual luxury surfaces.
prefix = prefix.replace("('EmeraldLeather', (.075,.245,.115), .43, 0, 'leather')", "('PeacockVelvet', (.018,.23,.245), .52, 0, 'velvet')")
prefix = prefix.replace("('LeatherWelt', (.055,.15,.065), .48, 0, 'leather')", "('TealWelt', (.013,.12,.14), .53, 0, 'velvet')")
prefix = prefix.replace("('OceanWeave', (.055,.255,.39), .84, 0, 'weave')", "('IvoryBoucle', (.88,.80,.65), .82, 0, 'herringbone')")
prefix = prefix.replace("('CreamWelt', (.92,.78,.51), .72, 0, 'weave')", "('SaddleLeather', (.42,.18,.065), .47, 0, 'leather')")
prefix = prefix.replace("('SunsetVelvet', (.73,.19,.095), .67, 0, 'velvet')", "('PlumLeather', (.18,.038,.095), .38, 0, 'leather')")
prefix = prefix.replace("('SunsetWelt', (.48,.09,.035), .72, 0, 'velvet')", "('PlumSaddleSeam', (.32,.13,.14), .5, 0, 'leather')")
prefix = prefix.replace("('HoneyOak', (.58,.30,.095)", "('SmokedOak', (.12,.067,.031)")
prefix = prefix.replace("('AgedBrass', (.67,.43,.13)", "('ChampagneBronze', (.72,.48,.20)")
prefix = prefix.replace("('OchrePillow', (.92,.52,.08)", "('AmberSuede', (.64,.30,.075)")
prefix = prefix.replace("('CreamKnit', (.91,.82,.64)", "('PearlSilk', (.96,.87,.69)")
# Fine, irregular looped fabric; the Medium herringbone was too coarse for boucle.
prefix = prefix.replace("elif kind == 'herringbone':", """elif name == 'IvoryBoucle':
        loops = np.sin(x*720+np.sin(y*145)*2)*np.sin(y*690+np.sin(x*161)*2)
        tone = 1+.018*loops+noise
        relief = .5+.22*loops
    elif name == 'PearlSilk':
        tone = 1+.012*np.sin(x*490)+noise*.25
        relief = .5+.03*np.sin(x*490)
    elif kind == 'herringbone':""")
prefix = prefix.replace('tone = 1+.12*grain+.035', 'tone = 1+.055*grain+.018')
exec(compile(prefix, __file__, 'exec'))

def rail(name, points, tile=8, radius=.015):
    return cord(name, points, tile, radius)

def slab(name, outline, z, h, tile):
    n=len(outline)
    vs=[(x,y,zz) for zz in (z-h/2,z+h/2) for x,y in outline]
    fs=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    fs.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    o=mesh(name,vs,fs,tile)
    be=o.modifiers.new('Soft joinery', 'BEVEL');be.width=min(.025,h*.25);be.segments=3
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=be.name)
    return o

def crown(x): return 1.22+.38*math.exp(-(x/.70)**2)+.10*(abs(x)/1.48)**4

def sovereign():
    outline=[(-1.47,-.50),(1.47,-.50),(1.47,.43),(-1.47,.43)]
    slab('Carved shaped walnut foundation',outline,.255,.17,6)
    box('Royal upholstered seat foundation',(0,-.025,.37),(2.88,.96,.22),0,.075)
    rail('Apron sweeping gold inlay',[(x,-.514,.27+.035*math.cos(x*2.1)) for x in np.linspace(-1.45,1.45,80)],8,.012)
    # Full padded back panels with a shaped arch, matching front and rear.
    for k in range(7):
        x=-1.20+k*.40;top=crown(x)
        o=cushion('Royal velvet flute %02d'%k,(x,.32,(.48+top)/2),(.424,.31,top-.48),0,.55)
        sewn_welt(o,1,'XZ',r=.004)
    path=[(x,.33,crown(x)+.015) for x in np.linspace(-1.43,1.43,100)]
    rail('Champagne carved crest',path,8,.035)
    rail('Walnut crest backing',[(x,y+.035,z+.015) for x,y,z in path],6,.035)
    # Continuous shaped rear shell closes the gaps between flute caps and crest.
    vertices=[];faces=[];segments=100
    for j in range(2):
        for i in range(segments+1):
            x=-1.44+2.88*i/segments
            vertices.append((x,.405,.40 if j==0 else crown(x)))
    for i in range(segments):faces.append((i,i+1,i+segments+2,i+segments+1))
    shell=mesh('Continuous arch upholstered backing',vertices,faces,0)
    solid=shell.modifiers.new('Upholstered arch thickness','SOLIDIFY');solid.thickness=.13
    bpy.context.view_layer.objects.active=shell;bpy.ops.object.modifier_apply(modifier=solid.name)
    for sign in (-1,1):
        cushion('Full supporting royal arm panel',(sign*1.37,-.04,.59),(.30,.94,.54),0,.38)
        arm=cushion('Swept royal arm',(sign*1.37,-.06,.86),(.32,1.03,.49),0,.53,rot=(0,math.radians(-sign*10),0))
        sewn_welt(arm,1,'XZ',r=.005)
        rail('Arm gilded scroll',[(sign*(1.40+.045*math.sin(t*math.pi)),-.50+t*.88,.87+.20*t+.035*math.sin(t*math.pi)) for t in np.linspace(0,1,50)],8,.026)
        # Curved legs plus separately modelled bronze shoes.
        for y in (-.36,.34):
            rail('Sculpted cabriole walnut leg',[(sign*(1.29+.055*math.sin(t*math.pi)),y-.055*(1-t),.05+t*.23) for t in np.linspace(0,1,20)],6,.048)
            leg('Gold leg sabot',(sign*1.29,y-.05,.045),.05,.055,.09,8)
    for i,x in enumerate((-.83,0,.83)):
        o=cushion('Royal velvet seat '+str(i+1),(x,-.14,.53),(.82,.77,.27),0,.43)
        sewn_welt(o,1,r=.005);sewn_welt(o,0,fraction=-.35,r=.004)
    # A stylized botanical crown and corner carvings, rather than a bulky crest.
    for sign in (-1,1):
        for j in range(3):
            o=cushion('Carved acanthus crown leaf',(sign*(.075+j*.095),.295,1.66-j*.038),(.18,.045,.07),8,.82,rot=(0,math.radians(sign*(32-j*11)),0),nu=20,nv=10)
        for j in range(3):
            cushion('Arm acanthus leaf',(sign*(1.38+(j-1)*.04),-.555,.73+j*.035),(.065,.035,.13),8,.85,rot=(0,math.radians(sign*(j-1)*25),0),nu=16,nv=8)
    for x in (-.94,.94):
        pillow('Embroidered pearl silk pillow',(x,.04,.89),(.43,.17,.43),10,(-8 if x<0 else 8),8,True)
    cushion('Amber velvet bolster',(0,.035,.79),(.60,.25,.24),9,.72)

def pearl_outline():
    # A cohesive shallow crescent with one continuous chaise, not a separate ottoman.
    front=[(-1.47,-.54),(-1.12,-.57),(-.65,-.48),(0,-.41),(.50,-.46),(.78,-.82),(1.03,-.98),(1.32,-.96),(1.49,-.80),(1.50,-.45)]
    back=[(1.5,.12),(1.35,.35),(.85,.48),(.3,.49),(-.3,.46),(-.9,.40),(-1.4,.23),(-1.5,.02)]
    return front+back

def pearl():
    outline=pearl_outline()
    for name,z,h,tile in [('Smoked oak lower plinth',.12,.17,7),('Champagne lower inlay',.21,.02,8),('Smoked oak upper plinth',.255,.07,7),('Champagne upper inlay',.298,.015,8),('Boucle floating foundation',.36,.12,2)]:slab(name,outline,z,h,tile)
    # Gently scalloped padded channels follow the curved back and arms.
    for i,x in enumerate(np.linspace(-1.32,1.28,7)):
        y=.29+.10*(1-(x/1.4)**2);top=1.10+.12*(1-(x/1.4)**2)
        o=cushion('Boucle curved back flute '+str(i),(x,y,(top+.42)/2),(.455,.29,top-.42),2,.50,rot=(0,0,math.radians(-x*9)))
        sewn_welt(o,3,'XZ',r=.005)
        # Rich saddle leather rear backing visible from behind, with tailored seams.
        shell=cushion('Saddle leather rear panel '+str(i),(x,y+.125,(top+.40)/2),(.46,.13,top-.40),3,.48,rot=(0,0,math.radians(-x*9)))
        sewn_welt(shell,3,'XZ',r=.004)
    for i,x in enumerate((-.98,-.31,.36)):
        y=-.115+.08*(1-(x/1.4)**2)
        o=cushion('Pearl crescent seat '+str(i),(x,y,.54),(.69,.76,.27),2,.45,rot=(0,0,math.radians(-x*8)))
        sewn_welt(o,3,r=.005)
    o=cushion('Continuous rounded chaise',(1.02,-.34,.54),(.87,1.25,.27),2,.58)
    sewn_welt(o,3,r=.005)
    o=cushion('Pearl swept left arm',(-1.38,-.12,.72),(.29,.87,.48),2,.52)
    sewn_welt(o,3,'XZ',r=.005)
    o=cushion('Saddle leather left arm wrap',(-1.49,-.11,.67),(.10,.88,.58),3,.40)
    sewn_welt(o,3,'XZ',r=.005)
    for x in (-1.0,.84):pillow('Caramel suede pillow',(x,.055,.85),(.36,.16,.37),9,-8 if x<0 else 8,3)
    pillow('Couture pearl accent',(.42,.0,.84),(.32,.16,.33),10,-8,3,True)

def midnight():
    box('Walnut floating foundation',(0,-.01,.24),(3.0,.99,.17),6,.065)
    box('Bronze perimeter base',(0,-.01,.17),(3.02,1.0,.045),8,.02)
    for x in (-1.20,1.20):
        # Two open bronze sled feet, flattened oval loops.
        cord('Sculptural bronze sled foot',[(x+.14*math.cos(a),.40*math.sin(a)-.01,.08+.04*math.cos(a)) for a in np.linspace(0,2*math.pi,65)],8,.028,True)
    box('Full figured walnut rear shell',(0,.405,.68),(3.02,.14,.88),6,.075)
    rail('Rear shell bronze perimeter',[(x,.487,1.10) for x in np.linspace(-1.43,1.43,60)],8,.012)
    for sign in (-1,1):
        box('Sculpted walnut outer arm',(sign*1.45,-.025,.65),(.19,1.0,.71),6,.07)
        o=cushion('Quilted plum exterior arm',(sign*1.55,-.03,.65),(.065,.88,.55),4,.45)
        # Diagonal saddle stitched diamond lattice on the outside panels.
        for slope in (-1,1):
            for intercept in np.arange(-.8,.9,.20):
                pts=[]
                for y in np.linspace(-.43,.37,65):
                    z=.65+intercept+slope*(y+.03)
                    if .42<z<.88:pts.append((sign*1.584,y,z))
                if len(pts)>1:rail('Exterior diamond saddle stitch',pts,5,.003)
        box('Polished walnut arm ledge',(sign*1.44,-.035,1.015),(.28,1.06,.075),6,.033)
        rail('Arm ledge bronze edge',[(sign*1.582,y,.99) for y in np.linspace(-.51,.44,45)],8,.009)
        o=cushion('Plum padded inner arm',(sign*1.33,-.03,.80),(.22,.88,.38),4,.44)
        sewn_welt(o,5,'XZ',r=.004)
    for i,x in enumerate((-.99,-.33,.33,.99)):
        o=cushion('Penthouse leather seat '+str(i),(x,-.11,.48),(.65,.77,.28),4,.43)
        sewn_welt(o,5,r=.0045)
        o=cushion('Tailored reclining back '+str(i),(x,.26,.87),(.65,.29,.62),4,.44,rot=(math.radians(-9),0,0))
        sewn_welt(o,5,'XZ',r=.004)
    for x in (-.90,.90):pillow('Pearl silk lumbar pillow',(x,-.015,.77),(.47,.15,.26),10,-5 if x<0 else 5,10)
    pillow('Plum embroidered accent',(-.98,.06,.88),(.34,.16,.35),4,-9,8,True)

# Standard saved sources, three descending LODs, atlas and FBX export machinery.
tail=authoring_source[authoring_source.index('def area('):]
tail=tail.replace('MediumCouches','HardCouches').replace('/Couches/Medium/','/Couches/Hard/').replace('MC','HC')
tail=tail.replace("models=[('medium_couch_01_chesterfield',chesterfield),('medium_couch_02_harbour_chaise',harbour),('medium_couch_03_sunset_club',sunset)]", "models=[('hard_couch_01_sovereign',sovereign),('hard_couch_02_pearl_atelier',pearl),('hard_couch_03_midnight_penthouse',midnight)]")
tail=tail.replace("['Medium_Couch_01_Chesterfield.png','Medium_Couch_02_Harbour_Chaise.png','Medium_Couch_03_Sunset_Club.png']", "['Hard_Couch_01_Sovereign.png','Hard_Couch_02_Pearl_Atelier.png','Hard_Couch_03_Midnight_Penthouse.png']")
tail=tail.replace("parts=[];build()", """parts=[];build()
    bpy.context.view_layer.update()
    points=[o.matrix_world@v.co for o in parts for v in o.data.vertices]
    low=Vector(tuple(min(v[k] for v in points) for k in range(3)))
    high=Vector(tuple(max(v[k] for v in points) for k in range(3)))
    scale=2.24/(high.x-low.x)
    depth_scale=min(1.0,1.10/((high.y-low.y)*scale))
    centre=(low+high)*.5
    # Bake fitted dimensions into geometry; saved prefab/instance scales stay 1.
    for o in parts:
        world=o.matrix_world.copy()
        for v in o.data.vertices:
            p=world@v.co
            v.co=((p.x-centre.x)*scale,(p.y-centre.y)*scale*depth_scale,(p.z-low.z)*scale)
        o.matrix_world=Matrix.Identity(4)
""")
tail=tail.replace("Couch Guys medium delivery art only. No prefab or gameplay changes.", "Hard-only luxury couch. Vehicle envelope fitted at authoring time, unit-scale saved prefab.")
tail=tail.replace('MEDIUM_COUCHES_COMPLETE','HARD_COUCHES_COMPLETE')
exec(compile(tail,__file__,'exec'))
