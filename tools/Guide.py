# -*- coding: utf-8 -*-
"""Optional documentation build. Run test.cmd for screenshots and optionally test-online.cmd --built for the live gallery."""
from pathlib import Path
import os, re
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.pdfbase import pdfmetrics as fm
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.pagesizes import A4
from reportlab.lib.utils import ImageReader

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'build'/'aha-操作指南.pdf'
IMG=ROOT/'build'/'preview'
FONT=Path(os.environ.get('WINDIR',r'C:\Windows'))/'Fonts'
for name,file in [('m','msyh.ttc'),('b','msyhbd.ttc'),('n','segoeui.ttf'),('nb','segoeuib.ttf'),('c','consola.ttf'),('cb','consolab.ttf')]:
    fm.registerFont(TTFont(name,str(FONT/file),subfontIndex=0))
W,H=A4
L=40
R=W-L
U=R-L
ink='#172033'
sub='#465775'
muted='#5C6C86'
accent='#264971'
lav='#EAF1FA'
soft='#F2F5F9'
line='#DBE4F1'
mint='#E2F6F0'
green='#126D5B'
orange='#AA521F'
peach='#FFF0E0'
white='#FFFFFF'
pdf=canvas.Canvas(str(OUT),pagesize=A4,pageCompression=1)
pdf.setTitle('aha 1.5.0 | 崩坏：星穹铁道双端时长统计 · 操作指南')
pdf.setAuthor('aha')
pdf.setSubject('Windows 前台计时、04:00 登录日历、iPhone 本地自动化、导入与核对')
pdf.setCreator('aha · Guide.py')
def color(hexcode):return HexColor(hexcode)
def text(x,y,s,sz=11.5,f='m',fill=ink,where='left'):
    pdf.setFillColor(color(fill));pdf.setFont(f,sz)
    width=fm.stringWidth(s,f,sz)
    xx=x if where=='left' else (x-width if where=='right' else x-width/2)
    if xx < 3 or xx+width>W-3:raise ValueError(('page overflow',s,xx+width))
    pdf.drawString(xx,H-y,s)
    return width
def rule(x,y,x2,y2,fill=line,weight=.8):
    pdf.setStrokeColor(color(fill));pdf.setLineWidth(weight)
    pdf.line(x,H-y,x2,H-y2)
def box(x,y,w,h,fill=soft,r=11,stroke=None):
    pdf.setFillColor(color(fill))
    if stroke:pdf.setStrokeColor(color(stroke));pdf.setLineWidth(.8)
    pdf.roundRect(x,H-y-h,w,h,r,fill=1,stroke=int(stroke is not None))
def dot(x,y,rad,fill):
    pdf.setFillColor(color(fill));pdf.circle(x,H-y,rad,stroke=0,fill=1)
def star(cx,cy,s,fill):
    pdf.setFillColor(color(fill));cy=H-cy
    p=pdf.beginPath();p.moveTo(cx,cy+s)
    for a,b,c,d in [(.14,.14,1,0),(.14,-.14,0,-1),(-.14,-.14,-1,0),(-.14,.14,0,1)]:
        p.curveTo(cx+a*s,cy+b*s,cx+a*s,cy+b*s,cx+c*s,cy+d*s)
    p.close();pdf.drawPath(p,fill=1,stroke=0)
def wrap(s,width,sz,f):
    lines=[];current=''
    for token in re.findall(r'[A-Za-z0-9+:.%_\\/#,-]+|\n|.',s):
        if token=='\n':lines.append(current.rstrip());current='';continue
        if current and fm.stringWidth(current+token,f,sz)>width:
            if (token in '。！？，、；）】”」》' or current[-1] in '《（“「【') and len(current)>1:
                run=re.search(r'[A-Za-z0-9+:.%_\\/#,-]+$',current)
                cut=run.start() if run and run.start()>0 else len(current)-1
                lines.append(current[:cut].rstrip());current=current[cut:]+token
            else:
                lines.append(current.rstrip());current=token.lstrip()
        else:current+=token
    if current:lines.append(current.rstrip())
    return lines
def para(x,y,s,w=U,sz=11.3,leading=19,fill=sub,f='m',maxlines=0):
    lines=wrap(s,w,sz,f)
    if maxlines and len(lines)>maxlines:raise ValueError(('paragraph too long',s,lines))
    for i,a in enumerate(lines):text(x,y+i*leading,a,sz,f,fill)
    return y+len(lines)*leading
def heading(y,title,x=L):text(x,y,title,15.5,'b')
def step(num,y,title,body,sz=11.3):
    dot(L+12,y-4,11.7,lav);text(L+12,y,float_label(num),10.8,'nb',accent,'center')
    text(L+35,y,title,13.3,'b')
    return para(L+35,y+21,body,U-35,sz,18.4,sub)
def float_label(num):return str(num)
def note(y,title,body,height,kind=0):
    f,t=[(lav,accent),(mint,green),(peach,orange)][kind]
    box(L,y,U,height,f,11)
    text(L+14,y+23,title,12,'b',t)
    bottom=para(L+14,y+43,body,U-28,10.8,17.4,ink)
    if bottom-17.4>y+height-7:raise ValueError(('note overflow',title,bottom))
def header(i,section,title,lead):
    pdf.bookmarkPage('p'+str(i))
    pdf.addOutlineEntry(title,'p'+str(i))
    pdf.drawImage(str(ROOT/'build'/'aha-icon.png'),L,H-54,29,29,mask='auto')
    text(L+33,47,'aha',21,'nb',ink)
    rule(L+80,30,L+80,49)
    text(L+92,44,section,10.5,'b',accent)
    text(R,44,('%02d  /  10'%i),10,'nb',muted,'right')
    rule(L,65,R,65)
    text(L,106,title,23,'b')
    para(L,132,lead,U,11.5,18.2,sub,maxlines=2)
    rule(L,795,R,795);text(L,816,'aha   1.5.0',10,'nb',accent)
    text(L+84,816,'星穹铁道双端时长统计',10,'m',muted)
    text(R,816,'本地保存   /   手动汇总',10,'m',muted,'right')
def finish():pdf.showPage()
def img(key,x,y,w):
    im=ImageReader(str(IMG/(key+'.png')));iw,ih=im.getSize()
    h=w*ih/iw
    box(x-1,y-1,w+2,h+2,white,3,line)
    pdf.drawImage(im,x,H-y-h,w,h,mask='auto')
    return y+h
def link(x,y,title,url):
    width=text(x,y,title,10,'m',accent)
    rule(x,y+2,x+width,y+2,'#9FB9DB',.6)
    pdf.linkURL(url,(x,H-y-4,x+width,H-y+12),relative=0,thickness=0)
def jump(x,y,title,n):
    width=text(x,y,title,10.5,'b',accent)
    rule(x,y+2,x+width,y+2,'#9FB9DB',.6)
    pdf.linkRect(title,'p'+str(n),(x,H-y-4,x+width,H-y+12),relative=0,thickness=0)
def row(y,key,val,em=False):
    text(L+16,y,key,11,'m',muted)
    text(L+155,y,val,11.5,'b' if em else 'm',accent if em else ink)
def codebar(y,number,caption):
    fill=lav if number==1 else mint;mark=accent if number==1 else green
    box(L,y,U,56,fill,10)
    text(L+15,y+33,caption,12.5,'b',mark)
    text(L+150,y+34,str(number)+',yyyy-MM-dd HH:mm:ssXXX',17.5,'cb',mark)
def external(code):return 'https://support.apple.com/zh-cn/guide/shortcuts/'+code+'/ios'

# 01
header(1,'快速开始','两台设备，一份游玩时长','电脑运行 aha，iPhone 用系统自带的快捷指令记录。需要汇总时，把同一份手机日志传到电脑。')
img('22-large',L,157,U)
text(L,477,'演示数据。点「今日游玩」换范围，点数字查明细，点「展开统计」看趋势。',10.3,'m',muted)
jump(R-106,477,'展开与换图  10',10)
note(492,'凌晨 4 点统一换日','首页、趋势、登录日历与每日 CSV 使用同一游戏日。午夜之后到 03:59 仍归前一天。',55,1)
step(1,575,'电脑上双击 aha.exe','Windows 10 / 11，使用 .NET Framework 4.8 或更高版本。先解压完整包，或单独保存 EXE。运行后即开始检查前台，无需登录、安装服务或管理员权限。')
step(2,646,'iPhone 上建立两条个人自动化','切入时记一行 1，切出时记一行 0。保存到手机本地，电脑关机或手机断网时仍可记录。首次设置和授权请由你在手机上完成。')
step(3,717,'拖入整份日志，先看预览再确认','重复事件不会增加时长。先试用可点「指南 → 打开演示窗口」。升级请先退出旧版。')
jump(L,774,'手机设置  02–04',2);jump(L+136,774,'导入与修正  05–06',5);jump(L+280,774,'登录日历  07',7);jump(L+403,774,'验算与维护  08–09',8)
finish()

# 02
header(2,'iPhone   /   准备','先选好本机文件夹','只需要「文件」和「快捷指令」。以下为设置示意，不同 iOS 版本的按钮名称和顺序可能略有不同。')
step(1,180,'在「我的 iPhone」新建 aha 文件夹','打开「文件」，点「浏览」并返回位置列表。点「我的 iPhone」→ 右上角「…」→「新建文件夹」，命名为 aha。')
box(L,245,U,85,soft)
text(L+16,268,'两条自动化都写到这里',10.5,'b',muted)
for off,size,txt in [(16,137,'我的 iPhone'),(181,95,'aha'),(306,192,'StarRail.txt')]:
    box(L+off,280,size,34,white,7,line)
    text(L+off+size/2,302,txt,12.5,'b',accent if off==306 else ink,'center')
for t in [166,291]:text(L+t,301,'→',14,'m',muted,'center')
step(2,370,'建立第一条 App 自动化','打开「快捷指令」→ 底部「自动化」→ 右上角「+」。首次使用时按提示点「新建自动化」或「创建个人自动化」。搜索并选择「App」。')
step(3,451,'选游戏，只勾「已打开」','点「选取」，搜索并勾选《崩坏：星穹铁道》，点「完成」。把触发条件设为「已打开」，取消「已关闭」，选择「立即运行」。')
box(L,512,U,119,soft)
row(538,'App','崩坏：星穹铁道',True)
rule(L+15,552,R-15,552)
row(577,'触发条件','已打开     ·     第一次打开和切回前台都会触发')
rule(L+15,590,R-15,590)
row(615,'运行方式','立即运行',True)
step(4,660,'进入操作编辑器','点「下一步」→「新建空白自动化」或「添加操作」。旧版 iOS 如有「运行前询问」，在保存前将它关闭并确认「不询问」。')
note(715,'先不要导入示例文件','手机用你自己的 StarRail.txt。完整包里的「示例日志」仅供在演示窗口中测试。',61,2)
finish()

# 03
header(3,'iPhone   /   写入日志','两条自动化，各做两个动作','先完成「已打开」，再重复相同步骤建立「已关闭」。只改变触发条件和日期格式最前面的数字。')
step(1,183,'添加「格式化日期」，处理「当前日期」','搜索「格式化日期」，点输入变量，选「当前日期」。也可以先加一个「日期」操作并选择当前日期，把它的结果交给「格式化日期」。展开箭头，日期格式选「自定」或「自定义」。')
text(L,259,'把对应的整行填进「格式化字符串」。使用英文逗号，日期与时间之间只有一个空格。',10.8,'m',sub)
codebar(277,1,'已打开  /  切入')
codebar(343,0,'已关闭  /  切出')
para(L,421,'请区分大小写。MM 是月份，mm 是分钟，HH 为 24 小时制，XXX 输出 +08:00 等时区偏移，零偏移也可能显示 Z。可从随附的手机设置文本复制，不要把示例日期直接填进去。',U,10.8,18,muted)
step(2,481,'添加「追加到文本文件」','搜索“追加”，选「追加到文本文件」。点内容位置，选择上一步的「格式化后的日期」变量。按下方示意填写，点「完成」。')
box(L,543,U,126,soft)
row(565,'内容','上一步格式化后的日期变量')
row(594,'文件夹','我的 iPhone → aha',True)
row(623,'文件路径 / 文件名','StarRail.txt',True)
row(652,'新行 / 换行','打开。使用追加，让旧内容保留下来。')
step(3,705,'再建一条，只勾「已关闭」','回到「自动化」，再点「+」。同样选择游戏与「立即运行」。重复两个动作，使用 0 开头的格式。两条都要指向同一文件夹和文件名。')
link(L,774,'Apple 指南 · App 触发条件',external('apde31e9638b'))
link(L+194,774,'自定义日期格式',external('apd8d9b19184'))
link(L+347,774,'个人自动化运行设置',external('apd602971e63'))
finish()

# 04
header(4,'iPhone   /   首次验证','先看文件里有没有两行','设置完成后做一次实际切入和切出。建议在手机解锁、可以看到权限提示的情况下先测一轮。')
step(1,180,'允许写入选定文件夹','第一次触发时可能弹出文件访问提示。核对是本机的 aha 文件夹后允许访问。如有「始终允许」选项，可选它以免每次询问。两条自动化可能分别请求一次权限。')
step(2,260,'打开游戏，停留约半分钟，再切到主屏幕','等几秒，回到「文件」→「我的 iPhone」→ aha，点开 StarRail.txt。应先看到 1 开头的开始行，再看到 0 开头的结束行，时间随实际操作变化。')
box(L,323,U,95,'#132038')
text(L+17,346,'格式示例   /   这里的两行相差 30 分钟',10.5,'m','#DDE7FD')
text(L+17,373,'1,2026-06-15 20:40:00+08:00',15,'c','#FFE0AA')
text(L+17,396,'0,2026-06-15 21:10:00+08:00',15,'c','#85E6D8')
step(3,455,'再切入、切出一次，确认旧行仍然在','现在应累计四行。如果只剩一行，检查是否误用了覆盖保存。如果内容挤在同一行，展开追加操作并开启新行。若只出现 1 或 0，核对两条自动化是否写入同一个本机文件。')
step(4,535,'需要汇总时传完整文件','长按 StarRail.txt →「共享」，使用你已有的传文件渠道，例如现有的文件传输工具、给自己的邮件或已在使用的外接存储。也可复制整段文字发送到电脑。传副本，保留手机原件。')
note(600,'首次运行后找不到文件','先检查自动化是否启用、是否选了本机文件夹和固定文件名。如果版本要求先有文件，可把随附「手机空白模板」中的 StarRail.txt 复制到 aha 文件夹。仅首次使用，已有日志时切勿覆盖。',82)
note(690,'手机可能漏记','锁屏、系统中断、文件权限失效或自动化运行失败，都可能缺行或造成时段过长。aha 不读取 iOS 屏幕使用时间，也不能自动还原一次完全没有触发的操作。',78,2)
link(L,783,'Apple 指南 · 首次访问权限',external('apd961a4fc65'))
finish()

# 05
header(5,'Windows   /   手机汇总','同一份文件可以反复导入','拖入 StarRail.txt，点「导入手机日志 → 选择文件」，或复制日志后按 Ctrl+V 粘贴。')
img('10-preview',L+27,157,U-54)
text(L,499,'图中的异常数字与新增数字可重合。两条新事件如果组成超长时段，就都会标为异常。',10.2,'m',muted)
step(1,537,'检查新增、重复、异常三项','事件按实际时刻排序。类型和时刻相同的事件只留一次。即使时区偏移不同，只要换算后是同一秒，就会识别为重复。空白行跳过。')
step(2,615,'勾「只看异常」，核对行号与原因','格式错误可点「返回编辑」修改这次导入的文本，也可导入后处理。不会改动原文件。没有结束的开始会保留，等下次导入新行后再配对。')
step(3,692,'点「确认导入」，在总览看日志截止时间','有异常会先打开「核对」。点「总览」，右下角显示最新有效事件的时间，悬停可看秒数。手机后来又玩过就再传一次完整文件。')
para(L,770,'支持 UTF-8 纯文本（可带 BOM）。文件上限 16 MiB，单次最多 20 万个非空行。',U,10.6,17,muted)
finish()

# 06
header(6,'Windows   /   日常使用','查明细，改错，导出 CSV','「按时段」显示实际起止，「按天汇总」在 04:00 拆分。也可在趋势图点日期查记录。')
img('04-daily',L+17,153,U-34)
text(L,500,'「按天汇总」同时给出电脑、iPhone、重叠和合计。上图为内置演示数据。',10.2,'m',muted)
step(1,538,'记错了一段，用「游玩明细 → 按时段 → 修改时段」','双击记录也可打开。日期和时间都可以改，跨午夜要填次日日期。仍在进行的电脑段请先暂停。漏掉整段可按 Ctrl+N，选择电脑或 iPhone。')
step(2,616,'出现警告，去「核对 → 待核对」','连续开始时，较早的一条等待核对，最近的一条与后续结束配对。孤立结束、缺失结束、同秒无法定序或格式错误，都可补录或忽略。超过 12 小时的手机时段默认待确认，阈值在「指南」中可改。')
step(3,708,'需要恢复或保存报表','要还原原记录，去「核对 → 已处理 → 撤销处理」。导出时点「游玩明细 → 按天汇总 → 导出 CSV」。按时段导出保留重叠，按范围截取。汇总前把筛选改为「累计」，可查看全部历史。')
finish()

# 07
header(7,'登录日历   /   每天 04:00','今天算哪一天？','按 Windows 本地时间，每天 04:00 至次日 04:00 是一个游戏日。跨过午夜时，日期标签保持不变。')
img('19-calendar',L+19,154,U-38)
text(L,497,'演示时间是 6 月 16 日 03:30，仍算 6 月 15 日。星标表示有记录，蓝框表示选中的游戏日。',10.2,'m',muted)
step(1,532,'一天最多点亮一次','两端任一有至少 1 秒有效前台时长，就点亮当天。登录根据游玩记录推算，无法核对服务器签到。手机需先导入，异常时段核对后才计入。')
step(2,603,'04:00 前后怎么玩','03:50 玩到 04:20，前一游戏日算 10 分钟，当天算 20 分钟。恰好在 04:00 结束只计前一天。今天还没玩会显示截至昨日的连续天数，整天漏掉才中断。')
step(3,674,'点日期查看或补录','点「查看时段」可按游戏日筛选并导出。点「补录当天」只预填日期，实际时间请自行填写。若玩到次日凌晨，请填次日日期。补导日志或修正后，连续天数自动重算。')
para(L,749,'简洁首页点连续天数打开完整日历，星标表示今日已登录。展开统计后，点「连续登录」可看小月历。',U,10.4,16,muted)
jump(L,782,'查看跨午夜与凌晨四点的验算示例   08',8)
finish()

# 08
header(8,'核算   /   示例','为什么合计是 70 分钟？','同一秒只计一次。各端先合并自身重叠，再计算两端的交集和并集。下面按 UTC+8 演示。')
box(L,152,U,201,soft)
a=L+90;b=R-22;unit=(b-a)/70
for mins,label in [(0,'20:00'),(40,'20:40'),(60,'21:00'),(70,'21:10')]:
    x=a+unit*mins
    text(x,183,label,10,'nb',muted,'center')
    rule(x,194,x,327,'#D7D9E8')
for y,label,start,end,c,v in [(212,'电脑',0,60,'#40649B','60 分钟'),(249,'iPhone',40,70,'#168B79','30 分钟'),(286,'重叠',40,60,'#FFCA98','20 分钟'),(323,'合计',0,70,'#142440','70 分钟')]:
    text(L+17,y+4,label,11,'b')
    box(a+unit*start,y-12,unit*(end-start),24,c,6)
    text(a+unit*(start+end)/2,y+4,v,10.6,'b',ink if label=='重叠' else white,'center')
heading(388,'在演示窗口复现，不写入真实历史')
para(L,413,'点「指南 → 打开演示窗口」。演示游戏日固定为 2026-06-15，首页「今日游玩」已带上面的例子。要从空白开始，在演示窗口的「指南」里点「清空演示记录」。以下各例单独测试。',U,11.2,19)
entries=[
('重复导入','补录电脑 2026-06-15 20:00 至 21:00。导入示例 StarRail.txt 两次，合计都为 01:10:00，第二次新增 0、重复 2。'),
('跨午夜','单独导入「02-跨午夜.txt」。23:50 至次日 00:20 的 30 分钟在「按天汇总」中都属于 6 月 15 日。'),
('只有开始','先导入「01-只有开始.txt」，合计为 0。再导入 StarRail.txt，补齐后只计 30 分钟。'),
('乱序与坏行','用「03-乱序与重复.txt」验证 4 行去重为 2 条事件。用「04-待核对.txt」检查缺失、孤立和超长示例。'),
('跨凌晨四点','单独导入「05-凌晨四点.txt」。6 月 14 日 10 分钟、15 日 20 分钟。连续 2 天，首页今日 20 分钟，累计 30 分钟。')]
for i,(title,body) in enumerate(entries):
    y=477+53*i
    if not i%2:box(L,y-17,U,51,soft,7)
    text(L+12,y+8,title,11,'b',accent)
    para(L+99,y+2,body,U-112,10.6,17,ink,maxlines=3)
para(L,759,'每周一 04:00 开始新的一周。每月 1 日 04:00 开始新的一月。按 Windows 本地时区换算，跨时区可能改变记录所属的游戏日。时段总长按实际经过的秒数计算。',U,10.3,16,muted)
finish()

# 09
header(9,'维护   /   验证','电脑监测与本地备份','应用只检查前台进程是否为 StarRail.exe。约每秒一次，前台挂机计入，启动器、后台和最小化不计。')
step(1,178,'开始、暂停和退出','双击启动，点右上角「暂停」或按 Ctrl+P 切换监测。最小化后留在系统托盘，双击图标还原，右键可退出。点主窗口右上角的「×」会保存并退出。下次双击重新监测。')
step(2,262,'用自己设备验证真实锁屏和休眠','打开游戏保持前台约 1 分钟，切走半分钟再切回。再分别测试 Win+L 锁屏、睡眠和唤醒。每次离开至少 1 分钟，再回到游戏。打开明细确认中断时间没有计入。采样边界有约 1 秒误差。')
step(3,349,'中断恢复与备份','程序把当前段写入 running.json。意外退出后只恢复到最后一次成功保存的前台采样，不延长到下次启动。系统时间跳变或采样间隔超过 2.5 秒时保守断开，可能少算。')
box(L,412,U,127,soft)
text(L+15,437,'本地数据目录',11.5,'b',ink)
text(L+15,461,r'%LOCALAPPDATA%\aha-StarRail',14.5,'cb',accent)
para(L+15,485,'点「指南 → 打开数据目录」。备份前先退出程序，复制整个文件夹。history.json 为正式账本，history.json.bak 是可用时的上一版。恢复先保留原件，再用确定完好的备份替换。CSV 仅供查看。',U-30,10.8,17.2,sub)
heading(575,'环境、隐私与源代码')
para(L,600,'Windows 10 / 11 需要 .NET Framework 4.8 或更高版本。程序为未签名的自制软件。可查看源码，或在「源码」目录运行 build.cmd 生成 build\\aha.exe。test.cmd 可复测核心和离屏界面。',U,11.2,18.5)
para(L,664,'程序不注入游戏、不读游戏内存、不抓包。账本、日志和异常行均为本地明文。图库仅请求米哈游的公开清单和静态图片，不上传游玩数据。',U,11.2,18.5)
note(692,'验证范围','已在 Windows 10 用测试窗口核对计时。iPhone 与真实游戏、物理锁屏和休眠、Windows 11 仍需按前述步骤现场验证。',69,1)
link(L,781,'Microsoft · 检查 .NET Framework 版本','https://learn.microsoft.com/zh-cn/dotnet/framework/install/how-to-determine-which-versions-are-installed')
finish()
# 10
header(10,'背景图库   /   版本更新','保留经典图，也能跟随新版本','首次使用默认显示经典图。点总览右上角的图片图标换图。下图选了艾莲，已点开「展开统计」。')
img('44-ellen-detail',L,154,U)
text(L,475,'按 Ctrl+T 展开或收起设备时长、七日趋势和补录。按 Ctrl 加左右方向键换图，F11 看原图，Esc 返回。',10.2,'m',muted)
img('39-live-gallery' if (IMG/'39-live-gallery.png').exists() else '27-wallpapers',L,493,238)
text(L+255,510,'按 Ctrl+B 换背景',12.4,'b',accent)
para(L+255,533,'第一张经典图始终保留。选中当期图，换期后会显示官方清单中同一位置的新图。顺序改变时，显示的角色也可能改变。',U-255,10.5,16.8,sub,maxlines=3)
para(L+255,592,'「开启本期轮换」会在下次启动时换到下一张。点单张可退出轮换。也能用 20 MiB 以内的本地 JPG 或 PNG。',U-255,10.5,16.8,sub,maxlines=4)
note(666,'图库多久更新一次？','正式窗口启动时和运行中每 6 小时自动检查。无需安装启动器。失败会保留旧图，30 分钟后重试。可在图库右上角关闭「自动更新」或点「检查更新」。演示模式不联网。',77)
link(L,764,'米哈游 · 启动器公开清单','https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=jGHBHlcOq1&language=zh-cn')
link(L+162,764,'星穹铁道 · 国服官网','https://sr.mihoyo.com/?nav=character')
link(L+306,764,'往期图片 · PlayStation 游戏页','https://www.playstation.com/en-us/games/honkai-star-rail/')
jump(L,785,'返回快速开始   01',1)
finish()
pdf.save()
print(OUT)
