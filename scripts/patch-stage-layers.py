"""Frame the stage's background calls without moving HUD or menu primitives."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1] / 'generated'
scope = 'using (Chronicles.WorldViewport.Begin(m)) '
pattern = re.compile(r'^( +)(CastlevaniaChronicles_main\.(?:func_8004E480|func_8004E8B8|GsSortFastBg)\(c, m\);)$', re.M)
for stage in range(1, 9):
    path = root / f'stage{stage}.cs'
    original = path.read_text()
    source = pattern.sub(lambda match: match[1] + scope + match[2], original)
    for function, wrapper in [('func_8004E694', 'Translucent'), ('GsSortBg', 'Background')]:
        source = source.replace(f'CastlevaniaChronicles_main.{function}(c, m);',
                                f'Chronicles.StageLayers.{wrapper}(c, m);')
    if scope not in source:
        raise ValueError(f'Missing stage {stage} terrain calls')
    if source != original:
        path.write_text(source)
