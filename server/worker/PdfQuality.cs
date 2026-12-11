using System;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.28 export pdf {high_quality, dpi} (cohete C1, 2026-11-27): the title-block logos came out blurred in the PDF. As the tested
// VaultCohete\cad\cajetin\PdfAlta.cs, the two SolidWorks preferences (PDF high quality and the DPI of pictures and OLE objects)
// are set only for this export and put back as they were in finally (they were False and 0 there). The drawing is not changed.
partial class Worker {
 static int PdfDpi(bool hq,int dpi,int before){return dpi>0?dpi:hq?Math.Max(before,600):before;}
 static object PdfWithQuality(IModelDoc2 d,string path,bool hq,int dpi){
  int tHq=(int)swUserPreferenceToggle_e.swPDFExportHighQuality,iDpi=(int)swUserPreferenceIntegerValue_e.swPDFExportOleDPI;
  bool hqBefore=sw.GetUserPreferenceToggle(tHq);int dpiBefore=sw.GetUserPreferenceIntegerValue(iDpi);int used=PdfDpi(hq,dpi,dpiBefore);
  try{sw.SetUserPreferenceToggle(tHq,hq);if(used!=dpiBefore)sw.SetUserPreferenceIntegerValue(iDpi,used);SaveNew(d,path,true);}
  finally{sw.SetUserPreferenceToggle(tHq,hqBefore);sw.SetUserPreferenceIntegerValue(iDpi,dpiBefore);}
  bool restored=sw.GetUserPreferenceToggle(tHq)==hqBefore&&sw.GetUserPreferenceIntegerValue(iDpi)==dpiBefore;
  return new{high_quality=hq,dpi=used,preferences_restored=restored,preferences_before=new{high_quality=hqBefore,dpi=dpiBefore}};
 }
}
