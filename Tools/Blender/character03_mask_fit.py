"""Shared Character03 mask fit in Blender world coordinates (metres)."""
from math import sqrt, exp

def fit_mask(point, outer=True):
    p=point.copy()
    centre=sqrt(max(0.0,1.0-(abs(p.x)/.231)**2))
    height=max(0.0,min(1.0,(p.z-1.54)/.222))
    # Leave ear anchors in place; lower the front edge beneath the moustache.
    p.z-=centre*(.060+.070*(1.0-height))
    # Give nose and moustache real clearance, rather than pushing through cloth.
    shell=-.257*sqrt(max(0.0,1.0-(p.x/.255)**2))-.012
    nose=.045*exp(-(p.x/.085)**2-((p.z-1.64)/.12)**2)
    # Preserve separate outer/inner surfaces; clamping both to one shell causes
    # overlapping faces and visible shading artifacts along the cloth edge.
    p.y=shell-nose+(-.0015 if outer else .0015)
    return p
