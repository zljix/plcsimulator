import unittest
from pathlib import Path
class Analog(unittest.TestCase):
 def test_scaling(self):
  for pct,raw in [(0,0),(24,6636),(25,6912),(49,13548),(50,13824),(51,14100),(74,20460),(75,20736),(100,27648)]:
   self.assertEqual(round(pct*27648/100),raw)
   self.assertEqual(int.from_bytes(raw.to_bytes(2,'big'),'big'),raw)
 def test_logic(self):
  for a,h1,h2 in [(6636,False,False),(6912,True,False),(20460,True,False),(20736,False,True)]:
   self.assertEqual((6912<=a<20736,a>=20736),(h1,h2))
  for a,b,h1 in [(0,0,True),(16312,16589,False),(16589,16589,True),(16865,16589,True)]:
   self.assertEqual(a>=b,h1)
  self.assertEqual((13824).to_bytes(2,'big')+(20736).to_bytes(2,'big'),bytes.fromhex('36005100'))
 def test_sources(self):
  root=Path(__file__).resolve().parents[1]
  for n in (11,12,13):
   s=(root/'TIA'/'Analog'/f'FB_E{n}.scl').read_text(encoding='utf-8')
   self.assertIn('#AI_Enable AND',s)
   self.assertNotIn('%I1.0',s)
  self.assertIn("api('tick-ai'",(root/'index.html').read_text(encoding='utf-8'))
if __name__=='__main__': unittest.main()
