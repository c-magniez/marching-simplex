# Marching Simplex

Unity repository implementing the meshing algorithm "Marching Simplex" described in [LINK].

![Project preview](imgs/unity-preview.gif?raw=true "Title")

## Getting Started

Download and extract the repository, or clone it with:

```bash
git clone https://github.com/c-magniez/marching-simplex.git
```

Then in Unity Hub "Add" > "Add project from disk" on the root folder of the repository.

Open "Scenes/SampleScene" to have an already set up scene.

It was created with 6000.1.5f1 but any more recent version should work too.

## Features

- Realtime GPU meshing algorithms in Unity (see code in 'Assets/Compute/')
- 3 meshing algorithms with customizable parameters:
    - Marching Simplex
    - Marching Cube
    - Marching Tetrahedra
- 7 scalar field models

## Acknowledgments

Thanks to [Cedric Zanni](https://members.loria.fr/CZanni/) and its obession with the [Tetragonal Disphenoid Honeycomb](https://en.wikipedia.org/wiki/Tetragonal_disphenoid_honeycomb).

I used [Sebastian's Lague Unity Marching Cube Compute Shaders repository](https://github.com/SebLague/Marching-Cubes) as a starting point for this repository.

Are included in the project, HLSL ports of the scalar field models under open licenses:
- Model "Mike" from Inigo Quilez
```
Copyright 2013 Inigo Quilez @iq
License Creative Commons Attribution-NonCommercial-ShareAlike 3.0 Unported License.
Link: https://www.shadertoy.com/view/MsXGWr
```
- Model "Elephant" from Inigo Quilez
```
Copyright 2016 Inigo Quilez @iq
License Creative Commons Attribution-NonCommercial-ShareAlike 3.0 Unported License.
Link: https://www.shadertoy.com/view/4dKGWm
```
- Model "Cables" from yuntaRobo
```
Copyright 2020 @yuntaRobo
License Creative Commons Attribution-NonCommercial-ShareAlike 3.0 Unported License.
Link: https://www.shadertoy.com/view/wlKXWc
```

## Future Work

Find a metric where Marching Simplex would be more interesting than Marching Cubes:
- ~~Fewer triangles generated~~
- ~~Better runtime~~
- ~~Easier to code~~
- Better support undersampling?
- More equilateral triangle generated?

Feel free to reach out if you have any suggestions/questions!
