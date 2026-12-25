"""Export the pinned official MiniFASNetV2 checkpoint to the supported ONNX contract.

Run in a separate tooling environment containing torch and onnx. The API never downloads models.
Upstream code and weights: minivision-ai/Silent-Face-Anti-Spoofing, Apache-2.0.
Keep the upstream LICENSE with exported weights. This script does not calibrate a threshold.
"""
import argparse
import hashlib
import importlib.util
import json
import shutil
from pathlib import Path

import torch

SOURCE_COMMIT = "b6d5f04ad78778917853b25c778acef6d5626d15"
SOURCE_SHA256 = "e498c4ec5e1ddfaba62b941a126c19d65aa564999f3309661fe43ee8bf38acd7"
WEIGHTS_SHA256 = "a5eb02e1843f19b5386b953cc4c9f011c3f985d0ee2bb9819eea9a142099bec0"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source-dir", type=Path, required=True,
                        help="Trusted directory with upstream MiniFASNet.py and 2.7_80x80_MiniFASNetV2.pth")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    licence = args.source_dir / "LICENSE"
    if not licence.is_file():
        raise ValueError("Keep the upstream LICENSE alongside the trusted source and checkpoint.")
    for path, expected in [(args.source_dir / "MiniFASNet.py", SOURCE_SHA256),
                           (args.source_dir / "2.7_80x80_MiniFASNetV2.pth", WEIGHTS_SHA256)]:
        if hashlib.sha256(path.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Use the unmodified upstream file from {SOURCE_COMMIT}: {path.name}")
    spec = importlib.util.spec_from_file_location("learnable_minifas", args.source_dir / "MiniFASNet.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    weights = args.source_dir / "2.7_80x80_MiniFASNetV2.pth"
    state = torch.load(weights, map_location="cpu", weights_only=True)
    state = {key.removeprefix("module."): value for key, value in state.items()}
    model = module.MiniFASNetV2(conv6_kernel=(5, 5))
    model.load_state_dict(state)
    model.eval()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    dummy = torch.zeros((1, 3, 80, 80), dtype=torch.float32)
    with torch.no_grad():
        torch.onnx.export(model, dummy, str(args.output), input_names=["input"], output_names=["logits"],
                          opset_version=11, do_constant_folding=True, dynamo=False)
        parity_input = torch.empty((1, 3, 80, 80), dtype=torch.float32)
        for channel, value in enumerate([10, 100, 200]):
            parity_input[:, channel].fill_(value)
        parity_logits = model(parity_input)[0].tolist()
    manifest = {
        "protocol": "minifasnetv2-2.7-80x80-v1", "sourceCommit": SOURCE_COMMIT,
        "input": "NCHW BGR float32 0..255; context crop scale 2.7; no mean or division",
        "output": "three logits; softmax live class index 1", "licence": "Apache-2.0",
        "weightsSha256": hashlib.sha256(weights.read_bytes()).hexdigest(),
        "onnxSha256": hashlib.sha256(args.output.read_bytes()).hexdigest(),
        "calibrated": False,
        "parityBgr": [10, 100, 200], "parityLogits": parity_logits,
    }
    args.output.with_suffix(".json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    shutil.copyfile(licence, args.output.with_suffix(".LICENSE"))
    print(json.dumps(manifest, indent=2))


if __name__ == "__main__":
    main()
