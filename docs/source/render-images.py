# Renders the pictures of the guide from the feature code. See the README.
import sys,json,subprocess,os
HERE=os.path.dirname(os.path.abspath(__file__))+'/';R=HERE+'../../';sys.path.insert(0,R+'tests');sys.dont_write_bytecode=True
import run,vtk
from cadquery import Solid,Vector as V
def tr(k): return {c['n']:c for c in json.loads(subprocess.run(['node',R+'tests/trace.js',R+f'gfmk2-{k}.fs',HERE+k+'-examples.js'],capture_output=True,text=True,check=True).stdout)}
T={'bin':tr('bin'),'base':tr('base')}
def bodies(k,n):
    c=T[k][n]; assert not c.get('err'),c
    return [b[1] for b in run.build(c['ops'])[0]]
one=lambda k,n:bodies(k,n)[0]
BL,GN,OR,PK,GY=(.45,.64,.84),(.55,.77,.62),(.93,.72,.42),(.8,.62,.75),(.74,.76,.79)
def shot(name,items,pos,foc=(0,0,0),up=(0,0,1),size=(1800,1100),zoom=1.0):
    ren=vtk.vtkRenderer();ren.SetBackground(1,1,1)
    for s,col in items:
        pd=s.toVtkPolyData(.02,.1,True)
        m=vtk.vtkPolyDataMapper();m.SetInputData(pd);m.ScalarVisibilityOff()
        a=vtk.vtkActor();a.SetMapper(m);a.GetProperty().SetColor(*col);a.GetProperty().SetAmbient(.25);a.GetProperty().SetDiffuse(.8);ren.AddActor(a)
        f=vtk.vtkFeatureEdges();f.SetInputData(pd);f.SetFeatureAngle(25);f.ColoringOff()
        e=vtk.vtkPolyDataMapper();e.SetInputConnection(f.GetOutputPort());e.ScalarVisibilityOff()
        a=vtk.vtkActor();a.SetMapper(e);a.GetProperty().SetColor(.15,.18,.22);a.GetProperty().SetLineWidth(2);ren.AddActor(a)
    w=vtk.vtkRenderWindow();w.SetOffScreenRendering(1);w.SetMultiSamples(8);w.SetSize(*size);w.AddRenderer(ren)
    c=ren.GetActiveCamera();c.ParallelProjectionOn();c.SetFocalPoint(*foc);c.SetPosition(*[p+q for p,q in zip(pos,foc)]);c.SetViewUp(*up);ren.ResetCamera();c.Zoom(zoom)
    w.Render();g=vtk.vtkWindowToImageFilter();g.SetInput(w);g.ReadFrontBufferOff()
    p=vtk.vtkPNGWriter();p.SetFileName(HERE+'images/'+name+'.png');p.SetInputConnection(g.GetOutputPort());p.Write()
    from PIL import Image,ImageChops
    im=Image.open(HERE+'images/'+name+'.png').convert('RGB');bb=ImageChops.difference(im,Image.new('RGB',im.size,(255,255,255))).getbbox()
    im.crop(bb).save(HERE+'images/'+name+'.png')
m=lambda s,x,y,z=0:s.translate(V(x,y,z))
cut=lambda s:s.cut(Solid.makeBox(400,60,90,V(-100,-60,-5)))
D=(-260,-420,380)
shot('hero',[(one('base','hero'),GY),(m(one('bin','hero'),0,42),BL),(m(one('bin','hero2'),0,0),OR),(m(one('bin','hero3'),126,42),GN)],D)
shot('styles',[(m(cut(one('bin',n)),x,0),BL) for n,x in(('plain',0),('light',60),('solid',120))],(-60,-420,230),size=(2000,900))
sc=one('bin','scoop').cut(Solid.makeBox(60,200,90,V(-60,-100,-5)))
shot('scoop',[(sc,BL)],(-420,-190,240))
shot('comp',[(one('bin','comp'),BL)],(0,-1,600),up=(0,1,0))
shot('under',[(one('bin','under'),BL)],(-200,-300,-420))
shot('bases',[(one('base','plain'),GY),(m(one('base','mag'),110,0),GY),(m(one('base','fill'),250,0),GY),(m(one('base','pocket'),380,0),GY)],(-60,-420,420),size=(2600,900))
b=bodies('base','drawer');P=[]
for i,(s,col) in enumerate(zip(b,(BL,GN,OR,PK))): P.append((m(s,14*(i%2),14*(i//2)),col))
shot('drawer',P,(0,-1,900),up=(0,1,0))
