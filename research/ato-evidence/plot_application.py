"""Anonymous application figure from saved development results."""
import json
from pathlib import Path
import matplotlib.pyplot as plt
import numpy as np

root=Path(__file__).resolve().parent
data=json.loads((root/'runs/taper-ablation-20261101/analysis.json').read_text())
plt.rcParams['font.sans-serif']=['Microsoft YaHei','SimHei','DejaVu Sans']
plt.rcParams['axes.unicode_minus']=False
fig, ax=plt.subplots(figsize=(10,6),dpi=140)
x=np.arange(3)
for offset,(variant,label,color) in enumerate([('baseline','原 V3','#336b98'),('untapered','反馈无末端衰减','#bf7042'),('tapered','反馈有末端衰减','#49826e')]):
    values=[data[variant][m]['success'] for m in ('Smooth','AirSaving','Punctual')]
    bars=ax.bar(x+(offset-1)*.24,values,.23,label=label,color=color)
    ax.bar_label(bars,labels=[f'{v}/14' for v in values],padding=4,fontsize=11)
ax.set_xticks(x,['平稳','省气','准点'])
ax.set_ylim(0,16)
ax.set_yticks(range(0,15,2))
ax.set_ylabel('成功的种子—工况组合数')
ax.set_title('末端衰减单变量消融：已查看开发工况',pad=18)
ax.legend(loc='upper center',bbox_to_anchor=(.5,-.10),ncol=3,frameon=False)
ax.spines[['top','right']].set_visible(False)
ax.grid(axis='y',alpha=.18)
ax.set_axisbelow(True)
fig.text(.06,.075,'2 个种子 × 7 种工况；每组合重复 2 次，共 252 次执行；重复不计为独立样本。',fontsize=10)
fig.text(.06,.04,'成功：首次到达 115–125 s、停车误差 ±5 m、无干预/超时/越速。仅为模拟结果，不证明实车性能。',fontsize=9)
fig.subplots_adjust(bottom=.25,top=.86)
fig.savefig(root/'application_taper_ablation.png')
print(root/'application_taper_ablation.png')
