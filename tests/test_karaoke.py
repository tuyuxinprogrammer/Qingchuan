import sys,unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"src"))
from karaoke import parse,sylt

class KaraokeTest(unittest.TestCase):
    def test_enhanced_lrc(self):
        lyrics="[offset:100]\n[00:01.00][00:03.00]<00:01.00>听<00:01.250>见<00:01.95>"
        self.assertEqual(parse(lyrics),[(900,[(900,1150,"听"),(1150,1850,"见")]),
                                       (2900,[(2900,3150,"听"),(3150,3850,"见")])])

    def test_text_karaoke_formats(self):
        expected=[(2000,[(2000,2400,"远"),(2400,3000,"方")])]
        self.assertEqual(parse("[2000,1000](2000,400,0)远(2400,600,0)方"),expected)
        self.assertEqual(parse("[2000,1000]远(2000,400)方(2400,600)"),expected)

    def test_plain_lrc(self):
        self.assertEqual(parse("[ar:Demo]\n[00:12.2]风吹过窗台"),[(12200,[(12200,-1,"风吹过窗台")])])

    def test_translation_keeps_original_timing(self):
        row=parse("[00:01.00]<00:01.00>听<00:01.50>见\n[00:01.00]Hear")[0]
        self.assertEqual(row[1][:2],[(1000,1500,"听"),(1500,-1,"见")])
        self.assertEqual(row[1][-1],(-2,-2," / Hear"))

    def test_sylt(self):
        rows=sylt([("听",0),("见",500),("\n远方",1500)])
        self.assertEqual([ms for ms,_ in rows],[0,1500])
        self.assertEqual(rows[0][1][1],(500,-1,"见"))

if __name__=="__main__":unittest.main()
