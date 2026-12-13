"""Synthetic nested perimeter measurements, short strokes and a hidden mark."""
from pypdf import PdfWriter
from pypdf.generic import read_object, ArrayObject, NameObject
from io import BytesIO

pdf = PdfWriter()
page = pdf.add_blank_page(600,600)
marks = ArrayObject()
page[NameObject('/Annots')] = marks

def add(name, attrs, flags=4):
    s = f'<< /Type /Annot /F {flags} /NM ({name}) /BS << /W 2 >> {attrs} >>'
    marks.append(pdf._add_object(read_object(BytesIO(s.encode('ascii')),None)))

for name, y in [('a',340),('b',300),('c',260)]:
    add(name, f'/Subtype /Line /C [1 0 0] /L [275 {y} 325 {y}] /Rect [274 {y-1} 326 {y+1}]')

for name, x, y in [('inner', 230,120),('outer',200,90)]:
    add(name, f'''/Subtype /PolyLine /C [0 0.4 0.8] /IT /PolyLineDimension
    /Vertices [{x+10} {600-y} {x} {590-y} {x} {y} {600-x} {y} {600-x} {600-y}]
    /Rect [{x-2} {y-2} {602-x} {602-y}]
    /Measure << /Type /Measure /Subtype /RL /R (1 pt = 0.01 m)
    /X [<< /U (m) /C 0.01 >>] /D [<< /U (m) /C 1 >>] >>''',516)

add('hidden','/Subtype /Line /L [275 315 325 315] /Rect [274 314 326 316]',2)
add('oval','/Subtype /Circle /Rect [50 245 110 340]')
add('rect','/Subtype /Square /Rect [45 225 135 385]')
add('ink','/Subtype /Ink /Rect [448 230 555 320] /InkList [[450 300 550 300] [450 250 550 250]]')
add('diag','/Subtype /Line /L [450 450 550 350] /Rect [449 349 551 451]')
pdf.write('obj/select-fixture.pdf')
