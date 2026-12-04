"""Bake the pier's cloud transport panorama and freight apron wear masks (NumPy/Pillow)."""
from pathlib import Path
import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Pier04"


def sample(grid, x, y, z):
    # Periodic horizontal domain, clamped altitude. Coordinates are in grid cells.
    z = np.clip(z, 0, grid.shape[0] - 1.001)
    ix, iy, iz = [np.floor(c).astype(np.int32) for c in (x, y, z)]
    fx, fy, fz = x - ix, y - iy, z - iz
    a, b = ix % grid.shape[2], (ix + 1) % grid.shape[2]
    c, d = iy % grid.shape[1], (iy + 1) % grid.shape[1]
    def plane(h):
        return ((1-fx)*grid[h,c,a] + fx*grid[h,c,b])*(1-fy) + ((1-fx)*grid[h,d,a] + fx*grid[h,d,b])*fy
    return plane(iz)*(1-fz) + plane(iz+1)*fz


def clouds():
    rng = np.random.default_rng(3504)
    nz, n = 52, 192
    z, y, x = np.ogrid[:nz,:n,:n]
    # Broad masses set the weather pattern. Finer volumes erode the edges of each bank.
    def noise(freq, vertical):
        src = rng.random((vertical+2,freq,freq), dtype=np.float32)
        return sample(src,x*freq/n,y*freq/n,z*vertical/nz)
    mass = .65*noise(5,1) + .24*noise(12,2) + .11*noise(26,4)
    detail = .58*noise(28,5) + .29*noise(53,9) + .13*noise(93,16)
    altitude = z / (nz-1)
    top = np.maximum(0, (mass-.43)*2.6)
    density = np.clip((top-altitude + (detail-.48)*.39)*9,0,1)
    density *= np.clip((altitude-.045 - .07*(1-detail))*23,0,1)
    density *= np.clip((mass-.43+(detail-.53)*.21)*9,0,1)
    # Optical depth looking from each voxel towards the late afternoon sun.
    cell, dz = 18/n, 2.2/(nz-1)
    angle, elev = np.deg2rad(39), np.deg2rad(47)
    lx, ly, lz = -np.sin(angle)*np.cos(elev), -np.cos(angle)*np.cos(elev), np.sin(elev)
    optical = np.zeros_like(density)
    for i in range(1,12):
        distance = i*.13
        optical += .13*sample(density,x+lx*distance/cell,y+ly*distance/cell,z+lz*distance/dz)
    lit = density*np.exp(-optical*3.3)
    width, height = 1536, 384
    mask = np.zeros((height,width,3),np.uint8)
    az = (np.arange(width)+.5)/width*2*np.pi-np.pi
    for row in range(0,height,12):
        elevation = (1-(np.arange(row,row+12)[:,None]+.5)/height)*np.pi*.5
        sy, cy = np.sin(elevation), np.cos(elevation)
        trans, direct = np.ones((12,width)), np.zeros((12,width))
        for i in range(64):
            h = (i+.5)/64
            distance = (1.05+h*2.2)/sy
            gx = 89 + distance*cy*np.sin(az)/cell
            gy = 37 + distance*cy*np.cos(az)/cell
            dens = sample(density,gx,gy,h*(nz-1))
            light = sample(lit,gx,gy,h*(nz-1))
            absorb = -np.expm1(-dens*2.2/64/sy*4.1)
            direct += trans*absorb*light/np.maximum(.001,dens)
            trans *= 1-absorb
        haze = np.clip((sy-.012)/.11,0,1)
        alpha = (1-trans)*haze
        mask[row:row+12,:,0] = np.rint(alpha*255)
        mask[row:row+12,:,1] = np.rint(direct*haze*255)
    Image.fromarray(mask).save(OUT/"Maritime cumulus.png")


def apron():
    x,z=np.meshgrid((np.arange(512)+.5)/512*14-7, 33-(np.arange(1536)+.5)/1536*66)
    tire=np.zeros_like(x)
    # The main haul track and two arcing turns into the service doors.
    for center,weight in [(-1.65,.48),(1.72,.53)]:
        path=center+.16*np.sin(z*.17+center)+.11*np.sin(z*.39)
        for wheel in (-.83,.83):
            d=x-path-wheel
            tire+=weight*np.exp(-(d/.39)**2)*(.75+.25*np.cos(z*.32+center))
    for start,hand in [(-17.5,1),(-3.7,-1),(11.2,1)]:
        progress=np.clip((z-start)/7,0,1)
        path=hand*(1.1+4.7*progress**1.75)
        envelope=np.clip((z-start+3)/3,0,1)*np.clip((start+8-z)/1.8,0,1)
        for wheel in (-.76,.76):
            tire+=.70*np.exp(-((x-path-wheel)/.16)**2)*envelope
    dust=np.exp(-((abs(x)-4.18)/.49)**2)*(.66+.27*np.cos(z*.44+x))
    data=np.stack((np.clip(tire,0,1),np.clip(dust,0,1),np.zeros_like(x)),axis=2)
    Image.fromarray(np.uint8(data*255)).save(OUT/"Apron wheel paths.png")


if __name__ == "__main__":
    apron()
    clouds()
