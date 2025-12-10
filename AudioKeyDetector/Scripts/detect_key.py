#!/usr/bin/env python3
"""
Key detection script using Essentia library.
This provides much more accurate key detection than simple correlation-based methods.

Requirements:
    pip install essentia

Usage:
    python detect_key.py <audio_file_path>
    
Output (JSON):
    {"key": "C", "scale": "major", "strength": 0.85, "algorithm": "essentia"}
"""

import sys
import json

def detect_key_essentia(audio_path: str) -> dict:
    """
    Detect the musical key using Essentia's KeyExtractor algorithm.
    
    Essentia's KeyExtractor uses a combination of:
    - HPCP (Harmonic Pitch Class Profile) features
    - Multiple key profiles (Temperley, Krumhansl, etc.)
    - Weighted correlation with key templates
    
    It's significantly more accurate than simple chroma-correlation methods.
    """
    try:
        import essentia.standard as es
        
        # Load audio at 44100 Hz (standard for music analysis)
        loader = es.MonoLoader(filename=audio_path, sampleRate=44100)
        audio = loader()
        
        # Use KeyExtractor - Essentia's main key detection algorithm
        # It internally computes HPCP and matches against multiple key profiles
        key_extractor = es.KeyExtractor()
        key, scale, strength = key_extractor(audio)
        
        return {
            "key": key,
            "scale": scale,
            "strength": float(strength),
            "algorithm": "essentia-keyextractor"
        }
        
    except ImportError:
        return {"error": "essentia not installed", "algorithm": "none"}
    except Exception as e:
        return {"error": str(e), "algorithm": "essentia-keyextractor"}


def detect_key_essentia_edma(audio_path: str) -> dict:
    """
    Detect key using EDMA (Electronic Dance Music Algorithm) profiles.
    Better for electronic/dance music.
    """
    try:
        import essentia.standard as es
        
        loader = es.MonoLoader(filename=audio_path, sampleRate=44100)
        audio = loader()
        
        # Use Key algorithm with EDMA profile (optimized for EDM)
        # First compute HPCP
        windowing = es.Windowing(type='blackmanharris62')
        spectrum = es.Spectrum()
        spectral_peaks = es.SpectralPeaks(orderBy='magnitude',
                                           magnitudeThreshold=0.00001,
                                           minFrequency=20,
                                           maxFrequency=3500,
                                           maxPeaks=60)
        hpcp = es.HPCP()
        key = es.Key(profileType='edma')  # EDM-optimized profile
        
        # Process in frames
        hpcp_frames = []
        for frame in es.FrameGenerator(audio, frameSize=4096, hopSize=2048):
            windowed = windowing(frame)
            spec = spectrum(windowed)
            frequencies, magnitudes = spectral_peaks(spec)
            hpcp_frame = hpcp(frequencies, magnitudes)
            hpcp_frames.append(hpcp_frame)
        
        # Average HPCP across all frames
        import numpy as np
        avg_hpcp = np.mean(hpcp_frames, axis=0)
        
        # Detect key
        detected_key, detected_scale, strength, _ = key(avg_hpcp.tolist())
        
        return {
            "key": detected_key,
            "scale": detected_scale,
            "strength": float(strength),
            "algorithm": "essentia-edma"
        }
        
    except ImportError:
        return {"error": "essentia not installed", "algorithm": "none"}
    except Exception as e:
        return {"error": str(e), "algorithm": "essentia-edma"}


def detect_key_with_multiple_profiles(audio_path: str) -> dict:
    """
    Try multiple key profiles and return the most confident result.
    Profiles: temperley, krumhansl, shaath, edmm, edma, braw, bgate
    """
    try:
        import essentia.standard as es
        import numpy as np
        
        loader = es.MonoLoader(filename=audio_path, sampleRate=44100)
        audio = loader()
        
        # Compute HPCP once
        windowing = es.Windowing(type='blackmanharris62')
        spectrum = es.Spectrum()
        spectral_peaks = es.SpectralPeaks(orderBy='magnitude',
                                           magnitudeThreshold=0.00001,
                                           minFrequency=20,
                                           maxFrequency=3500,
                                           maxPeaks=60)
        hpcp = es.HPCP()
        
        hpcp_frames = []
        for frame in es.FrameGenerator(audio, frameSize=4096, hopSize=2048):
            windowed = windowing(frame)
            spec = spectrum(windowed)
            frequencies, magnitudes = spectral_peaks(spec)
            hpcp_frame = hpcp(frequencies, magnitudes)
            hpcp_frames.append(hpcp_frame)
        
        avg_hpcp = np.mean(hpcp_frames, axis=0).tolist()
        
        # Try different profiles
        profiles = ['temperley', 'krumhansl', 'edma', 'edmm', 'bgate', 'braw']
        results = []
        
        for profile in profiles:
            try:
                key_algo = es.Key(profileType=profile)
                detected_key, detected_scale, strength, _ = key_algo(avg_hpcp)
                results.append({
                    "key": detected_key,
                    "scale": detected_scale,
                    "strength": float(strength),
                    "profile": profile
                })
            except:
                continue
        
        if not results:
            return {"error": "No profiles succeeded", "algorithm": "none"}
        
        # Vote for the best key
        from collections import Counter
        votes = Counter()
        for r in results:
            key_sig = f"{r['key']} {r['scale']}"
            votes[key_sig] += r['strength']
        
        best_key_sig = votes.most_common(1)[0][0]
        best_key, best_scale = best_key_sig.split()
        
        # Find average strength for best key
        best_strengths = [r['strength'] for r in results 
                         if r['key'] == best_key and r['scale'] == best_scale]
        avg_strength = np.mean(best_strengths) if best_strengths else 0.5
        
        # List all profile results
        all_results = {r['profile']: f"{r['key']} {r['scale']} ({r['strength']:.2f})" 
                       for r in results}
        
        return {
            "key": best_key,
            "scale": best_scale,
            "strength": float(avg_strength),
            "algorithm": "essentia-ensemble",
            "all_profiles": all_results
        }
        
    except ImportError:
        return {"error": "essentia not installed", "algorithm": "none"}
    except Exception as e:
        return {"error": str(e), "algorithm": "essentia-ensemble"}


def main():
    if len(sys.argv) < 2:
        print(json.dumps({"error": "No audio file specified"}))
        sys.exit(1)
    
    audio_path = sys.argv[1]
    algorithm = sys.argv[2] if len(sys.argv) > 2 else "ensemble"
    
    if algorithm == "edma":
        result = detect_key_essentia_edma(audio_path)
    elif algorithm == "basic":
        result = detect_key_essentia(audio_path)
    else:  # ensemble
        result = detect_key_with_multiple_profiles(audio_path)
    
    print(json.dumps(result))


if __name__ == "__main__":
    main()
