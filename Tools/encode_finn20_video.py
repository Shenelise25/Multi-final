from pathlib import Path
import json,subprocess
root=Path(__file__).resolve().parents[1]
submission=root/'Submission'/'Finn'
validation=(submission/'gameplay_validation.txt').read_text()
if 'RESULT=PASS' not in validation: raise SystemExit('Gameplay validation must PASS before making submission video')
frames=Path((submission/'frames_path.txt').read_text().strip())
rows=[line.split('\t') for line in (submission/'gameplay_chapters.tsv').read_text().splitlines()]
count=len(list(frames.glob('*.jpg')))
def stamp(t):
 ms=round(t*1000); h,ms=divmod(ms,3600000);m,ms=divmod(ms,60000);s,ms=divmod(ms,1000)
 return f'{h:02}:{m:02}:{s:02},{ms:03}'
subtitles=[]
for i,row in enumerate(rows):
 end=float(rows[i+1][0]) if i+1<len(rows) else count/24
 subtitles.append(f'{i+1}\n{stamp(float(row[0]))} --> {stamp(end)}\nFINN / FINAL 20 | {row[1]}\n{row[2]}\n')
(submission/'gameplay_subtitles.srt').write_text('\n'.join(subtitles),encoding='utf-8')
ffmpeg=subprocess.check_output(['powershell','-NoProfile','-Command','(Get-Command ffmpeg).Source'],text=True).strip()
cmd=[ffmpeg,'-hide_banner','-y','-framerate','24','-i',str(frames/'%05d.jpg'),'-vf',"subtitles=filename='Submission/Finn/gameplay_subtitles.srt':force_style='FontName=Arial,FontSize=19,Alignment=8,MarginV=18,Outline=2,Shadow=1'",'-c:v','libx264','-preset','medium','-crf','18','-pix_fmt','yuv420p','-movflags','+faststart',str(submission/'Finn_Final20_Gameplay.mp4')]
with (submission/'video_encode.log').open('w') as log: subprocess.run(cmd,cwd=root,stdout=log,stderr=log,check=True)
print('Encoded',count,'frames at 24 FPS:',round(count/24,2),'seconds')
