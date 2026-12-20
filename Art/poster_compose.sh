# Puts the centrepiece on a picture of the world. bash poster_compose.sh <world shot 3840x2160> <centrepiece.png> <out folder>
M="/c/Program Files/ImageMagick-7.1.1-Q16-HDRI/magick.exe"; BG=$1; EM=$2; O=$3; T=$(mktemp -d); T=$(cygpath -m "$T")
"$M" "$BG" -channel R -evaluate multiply 1.04 +channel -level 8%,88%,1.05 -sigmoidal-contrast 3x50% -modulate 102,135 "$T/bg.png"
# Sun rays from behind the centrepiece, fading outwards.
python - "$T/rays.txt" <<'P'
import math,sys
n=18; cx,cy=1920,1120; out=[]
for i in range(n):
    a=2*math.pi*(i+.25)/n; b=a+math.pi/n
    out.append("polygon %d,%d %d,%d %d,%d"%(cx,cy,cx+3000*math.cos(a),cy+3000*math.sin(a),cx+3000*math.cos(b),cy+3000*math.sin(b)))
open(sys.argv[1],"w").write(" ".join(out))
P
"$M" -size 3840x2160 xc:black -fill white -draw "@$T/rays.txt" -blur 0x2 "$T/rays.png"
"$M" -size 3840x3840 radial-gradient:white-black -gravity center -crop 3840x2160+0+0 +repage -evaluate multiply 0.5 "$T/fade.png"
"$M" "$T/rays.png" "$T/fade.png" -compose multiply -composite "$T/mask.png"
# With "sky" as fourth word: only on the sky: whatever joins the top edge and is nearly as smooth, so palms and jetty stay in front.
if [ "$4" = sky ]; then
"$M" "$BG" -blur 0x1.5 -fuzz 5% -fill magenta -draw "color 10,10 floodfill" -fill black +opaque magenta -fill white -opaque magenta -colorspace gray -blur 0x1.2 "$T/sky.png"
"$M" "$T/mask.png" "$T/sky.png" -compose multiply -composite "$T/mask.png"
fi
"$M" -size 3840x2160 xc:"#fff0c4" "$T/mask.png" -alpha off -compose CopyOpacity -composite "$T/light.png"
"$M" "$EM" -trim +repage -resize x1500 "$T/em.png"
"$M" "$T/em.png" \( +clone -background "#0b2530" -shadow 60x28+0+26 \) +swap -background none -layers merge +repage "$T/em2.png"
"$M" "$T/bg.png" "$T/light.png" -composite \( "$T/em2.png" \) -gravity center -geometry +0+8 -composite -alpha off -depth 8 "$O/BEACH_poster_16x9.png"
"$M" "$O/BEACH_poster_16x9.png" -gravity center -crop 3840x1646+0+0 +repage "$O/BEACH_poster_21x9.png"; rm -r "$T"
