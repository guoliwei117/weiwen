/* Copyright (c) 2014 David Stier

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.


******Jello Physics was born out of Walabers JellyPhysics. As such, the JellyPhysics license has been include.
******The original JellyPhysics library may be downloaded at http://walaber.com/wordpress/?p=85.


Copyright (c) 2007 Walaber

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
 */
// Extracted from Jello-Physics 1219acf. Compatibility types live in JelloAdapter.cs.
namespace Jello {
    static partial class JelloVectorTools { public static Vector2 calculateSpringForce(Vector2 positionA, Vector2 velocityA, Vector2 positionB, Vector2 velocityB, float distance, float stiffness, float damping)
    {
		if(positionA == positionB)
			return Vector2.zero;

		float dist = Vector2.Distance(positionA, positionB);
		Vector2 BtoA = (positionA - positionB) / dist;
        
        dist = distance - dist;

        return BtoA * ((dist * stiffness) - (Vector2.Dot(velocityA - velocityB, BtoA) * damping));  
    }
        public static Vector2 getPerpendicular(Vector2 vector)
    {
        return new Vector2(-vector.y, vector.x);
    } }
    sealed partial class JelloPointMass { public void integrate (float deltaTime)
	{
		 if (mMass != Mathf.Infinity)
        {

			//main choice. others work well also.
			force += externalForce + persistantForce;
			velocity += force * mInverseMass * deltaTime;
			mPosition += velocity * deltaTime + 0.5f * force * mInverseMass * deltaTime * deltaTime;


			/*Vector2 nextPos = position + (position - prevPosition) + force * mInverseMass * deltaTime * deltaTime;
			prevPosition = position;
			position = nextPos;
			velocity = (position - prevPosition) / deltaTime;*/
        }
	} }
    sealed partial class JelloPressureBody { public override void accumulateInternalForces(float deltaTime)
    {
		//spring forces calculated here
		base.accumulateInternalForces(deltaTime);
		// internal forces based on pressure equations.  we need 2 loops to do this.  one to find the overall volume of the
		// body, and 1 to apply forces.  we will need the normals for the edges in both loops, so we will cache them and remember them.
		int j;
		Vector2 edge;
		Vector2 pressureV;

		mVolume = 0f;

		if(prevScale != Scale)
		{
			scaleRatio = Vector2.Distance(Vector2.zero, (Vector2)Scale) * 0.8761f;
			prevScale = Scale;
		}

		// first calculate the volume of the body, and cache normals as we go.
		for (int i = 0; i < mEdgePointMasses.Length; i++)
		{
			j = i + 1 < mEdgePointMasses.Length ? i + 1 : 0;

			edge = JelloVectorTools.getPerpendicular(mEdgePointMasses[j].Position - mEdgePointMasses[i].Position);

			//cache edge length
			mEdgeLengthList[i] = Vector2.Distance(Vector2.zero, edge); //TODO consider incorporating collision info class?
		
			// cache normal
			mNormalList[i] = edge;
			if(mEdgeLengthList[i] != 0f)
				mNormalList[i] /= mEdgeLengthList[i];

			if(Shape.winding == JelloClosedShape.Winding.CounterClockwise)
				mNormalList[i] *= -1f;

			// add to volume
			mVolume += 0.5f * (mEdgePointMasses[j].Position.x - mEdgePointMasses[i].Position.x) * (mEdgePointMasses[j].Position.y + mEdgePointMasses[i].Position.y); 
		}

		mVolume = Mathf.Abs(mVolume);
		mInverseVolume = 1 / mVolume;

		// now loop through, adding forces!
		for (int i = 0; i < mEdgePointMasses.Length; i++)
		{
			j = i + 1 < mEdgePointMasses.Length ? i + 1 : 0;
			
			pressureV = mNormalList[i] * mInverseVolume *  mEdgeLengthList[i]  * mGasAmount * scaleRatio;

			mEdgePointMasses[ i ].force += pressureV;
			mEdgePointMasses[ j ].force += pressureV;
		}
    } }
}
